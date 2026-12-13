namespace PokazTiney.Api.Services;

public sealed record OrderPaymentResult(bool Succeeded, string? PaymentReference = null, string? Error = null);

public interface IOrderPaymentGateway
{
    Task<OrderPaymentResult> PayAsync(string orderNumber, string method, decimal amount, string currency, string? email, CancellationToken ct);
}

public sealed class UnavailableOrderPaymentGateway : IOrderPaymentGateway
{
    public Task<OrderPaymentResult> PayAsync(string orderNumber, string method, decimal amount, string currency, string? email, CancellationToken ct) =>
        Task.FromResult(new OrderPaymentResult(false, Error: "Оплата карткою тимчасово недоступна. Спробуйте пізніше."));
}
