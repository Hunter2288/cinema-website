namespace PokazTiney.Api.Models;

public class SeatHold
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public Session Session { get; set; } = null!;
    public string SeatNumber { get; set; } = string.Empty;
    public string HoldToken { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
}
