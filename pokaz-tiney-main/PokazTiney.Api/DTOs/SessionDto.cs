namespace PokazTiney.Api.DTOs;

public class SessionDto
{
    public int Id { get; set; }
    public int MovieId { get; set; }
    public string MovieTitle { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public string Hall { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int PaidTicketCount { get; set; }
    public string MovieGenre { get; set; } = string.Empty;
    public int MovieDurationMinutes { get; set; }
    public string? MoviePosterUrl { get; set; }
    public string? MovieFormat { get; set; }
    public string? MovieAgeRating { get; set; }
}
