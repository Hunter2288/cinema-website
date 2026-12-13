using System.ComponentModel.DataAnnotations.Schema;

namespace PokazTiney.Api.Models;

public enum RefundRequestStatus
{
    Pending,
    Succeeded
}

public class RefundRequest
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string Provider { get; set; } = "LiqPay";
    public string Currency { get; set; } = "UAH";
    [Column(TypeName = "decimal(18,2)")] public decimal Amount { get; set; }
    public RefundRequestStatus Status { get; set; } = RefundRequestStatus.Pending;
    public string? ProviderPaymentId { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
}
