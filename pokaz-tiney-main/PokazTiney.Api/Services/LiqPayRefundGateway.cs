using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace PokazTiney.Api.Services;

public sealed class LiqPayRefundGateway : IRefundGateway
{
    private readonly HttpClient _httpClient;
    private readonly LiqPayOptions _options;

    public LiqPayRefundGateway(HttpClient httpClient, IOptions<LiqPayOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<RefundGatewayResult> RefundAsync(string orderNumber, string paymentReference, decimal amount, string currency, string? email, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.PublicKey) || string.IsNullOrWhiteSpace(_options.PrivateKey))
            return new(false, Error: "LiqPay credentials are not configured.");
        if (!long.TryParse(paymentReference, out var liqPayPaymentId) || liqPayPaymentId <= 0)
            return new(false, Error: "A valid LiqPay payment ID is required for the refund.");

        var payload = new Dictionary<string, object?>
        {
            ["version"] = 7,
            ["public_key"] = _options.PublicKey,
            ["action"] = "refund",
            ["amount"] = amount,
            ["currency"] = currency,
            ["order_id"] = orderNumber,
            ["payment_id"] = liqPayPaymentId
        };
        if (!string.IsNullOrWhiteSpace(email)) payload["sender_email"] = email;

        var json = JsonSerializer.Serialize(payload);
        var data = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        var digest = SHA3_256.HashData(Encoding.UTF8.GetBytes(_options.PrivateKey + data + _options.PrivateKey));
        var signature = Convert.ToBase64String(digest);

        try
        {
            using var response = await _httpClient.PostAsync(_options.Endpoint,
                new FormUrlEncodedContent(new Dictionary<string, string> { ["data"] = data, ["signature"] = signature }), ct);
            if (!response.IsSuccessStatusCode)
                return new(false, Error: $"LiqPay returned HTTP {(int)response.StatusCode}.");

            using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var root = body.RootElement;
            var result = ReadString(root, "result");
            var status = ReadString(root, "status");
            var paymentId = ReadString(root, "payment_id");
            var errorDescription = ReadString(root, "err_description");
            if (result == "ok" && status == "reversed")
                return new(true, paymentId);

            var error = string.IsNullOrWhiteSpace(errorDescription)
                ? $"LiqPay did not confirm the refund (result: {result ?? "no response"}, status: {status ?? "unknown"})."
                : errorDescription;
            return new(false, paymentId, error);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(false, Error: "LiqPay request timed out.");
        }
        catch (HttpRequestException exception)
        {
            return new(false, Error: $"LiqPay request failed: {exception.Message}");
        }
        catch (JsonException)
        {
            return new(false, Error: "LiqPay returned an unreadable response.");
        }
    }

    private static string? ReadString(JsonElement json, string property)
    {
        if (!json.TryGetProperty(property, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }
}
