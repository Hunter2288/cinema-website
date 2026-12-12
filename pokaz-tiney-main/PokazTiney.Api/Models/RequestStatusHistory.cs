namespace PokazTiney.Api.Models;

public class RequestStatusHistory
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public CorporateRequest Request { get; set; } = null!;
    public RequestStatus? PreviousStatus { get; set; }
    public RequestStatus Status { get; set; }
    public string? Reason { get; set; }
    public int? ChangedByUserId { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
