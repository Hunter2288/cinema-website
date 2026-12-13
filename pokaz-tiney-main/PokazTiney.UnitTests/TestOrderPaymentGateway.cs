using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

internal sealed class TestOrderPaymentGateway : IOrderPaymentGateway
{
    public OrderPaymentResult Result { get; set; } = new(true, "2417662437");
    public int CallCount { get; private set; }

    public Task<OrderPaymentResult> PayAsync(string orderNumber, string method, decimal amount, string currency, string? email, CancellationToken ct)
    {
        CallCount++;
        return Task.FromResult(Result);
    }
}
