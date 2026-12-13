using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class LiqPayRefundGatewayTests
{
    [Fact]
    public async Task Refund_ReturnsNotConfiguredWithoutSendingRequestWhenCredentialsAreMissing()
    {
        var handler = new RecordingHandler((_, _) => throw new InvalidOperationException("The gateway should not be called."));
        var gateway = new LiqPayRefundGateway(new HttpClient(handler),
            Options.Create(new LiqPayOptions { PublicKey = " ", PrivateKey = null }));

        var result = await gateway.RefundAsync("PT-1", "2417662437", 105m, "UAH", null, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("not configured", result.Error);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Refund_SendsSignedRefundAndRequiresReversedStatus()
    {
        var handler = new RecordingHandler((request, _) =>
        {
            Assert.Equal("https://gateway.test/refund", request.RequestUri!.ToString());
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("{\"result\":\"ok\",\"status\":\"reversed\",\"payment_id\":2417662437}")
            });
        });
        var options = new LiqPayOptions
        {
            PublicKey = "public-test",
            PrivateKey = "private-test",
            Endpoint = "https://gateway.test/refund"
        };
        var gateway = new LiqPayRefundGateway(new HttpClient(handler), Options.Create(options));

        var result = await gateway.RefundAsync("PT-ORDER", "2417662437", 105.25m, "UAH", "guest@example.com", CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("2417662437", result.PaymentId);
        Assert.Equal(1, handler.CallCount);
        Assert.NotNull(handler.Data);
        Assert.NotNull(handler.Signature);
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(handler.Data!));
        using var body = JsonDocument.Parse(json);
        Assert.Equal("refund", body.RootElement.GetProperty("action").GetString());
        Assert.Equal(7, body.RootElement.GetProperty("version").GetInt32());
        Assert.Equal("PT-ORDER", body.RootElement.GetProperty("order_id").GetString());
        Assert.Equal(2417662437, body.RootElement.GetProperty("payment_id").GetInt64());
        Assert.Equal(105.25m, body.RootElement.GetProperty("amount").GetDecimal());
        Assert.Equal("UAH", body.RootElement.GetProperty("currency").GetString());
        Assert.Equal("guest@example.com", body.RootElement.GetProperty("sender_email").GetString());
        var expectedSignature = Convert.ToBase64String(SHA3_256.HashData(
            Encoding.UTF8.GetBytes(options.PrivateKey + handler.Data + options.PrivateKey)));
        Assert.Equal(expectedSignature, handler.Signature);
    }

    [Fact]
    public async Task Refund_DoesNotMarkRefundSuccessfulForNonReversedResponse()
    {
        var handler = new RecordingHandler((_, _) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("{\"result\":\"ok\",\"status\":\"processing\"}")
        }));
        var gateway = new LiqPayRefundGateway(new HttpClient(handler), Options.Create(new LiqPayOptions
        {
            PublicKey = "public-test",
            PrivateKey = "private-test"
        }));

        var result = await gateway.RefundAsync("PT-ORDER", "2417662437", 50m, "UAH", null, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("processing", result.Error);
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        public int CallCount { get; private set; }
        public string? Data { get; private set; }
        public string? Signature { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            var form = await request.Content!.ReadAsStringAsync(cancellationToken);
            var values = form.Split('&').Select(part => part.Split('=', 2))
                .ToDictionary(pair => Uri.UnescapeDataString(pair[0]), pair => Uri.UnescapeDataString(pair[1]));
            Data = values["data"];
            Signature = values["signature"];
            return await respond(request, cancellationToken);
        }
    }
}
