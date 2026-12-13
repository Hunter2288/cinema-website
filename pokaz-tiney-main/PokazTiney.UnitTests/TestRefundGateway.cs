using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

internal sealed class TestRefundGateway(RefundGatewayResult? result = null) : IRefundGateway
{
    public int CallCount { get; private set; }
    public string? OrderNumber { get; private set; }
    public string? PaymentReference { get; private set; }
    public decimal Amount { get; private set; }
    public string? Currency { get; private set; }

    public Task<RefundGatewayResult> RefundAsync(string orderNumber, string paymentReference, decimal amount, string currency, string? email, CancellationToken ct)
    {
        CallCount++;
        OrderNumber = orderNumber;
        PaymentReference = paymentReference;
        Amount = amount;
        Currency = currency;
        return Task.FromResult(result ?? new RefundGatewayResult(true, "test-payment-id"));
    }
}
