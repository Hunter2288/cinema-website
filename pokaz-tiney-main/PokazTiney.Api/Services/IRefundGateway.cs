namespace PokazTiney.Api.Services;

public sealed record RefundGatewayResult(bool Succeeded, string? PaymentId = null, string? Error = null);

public interface IRefundGateway
{
    Task<RefundGatewayResult> RefundAsync(string orderNumber, string paymentReference, decimal amount, string currency, string? email, CancellationToken ct);
}

public sealed class LiqPayOptions
{
    public string? PublicKey { get; set; }
    public string? PrivateKey { get; set; }
    public string Endpoint { get; set; } = "https://www.liqpay.ua/api/request";
}
