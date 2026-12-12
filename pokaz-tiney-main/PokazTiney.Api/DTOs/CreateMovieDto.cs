using System.ComponentModel.DataAnnotations;

namespace PokazTiney.Api.DTOs;

public class CreateMovieDto
{
    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Genre { get; set; } = string.Empty;

    [Range(1, 600)]
    public int DurationMinutes { get; set; }

    public string? PosterUrl { get; set; }
    public string? BackdropUrl { get; set; }
    public string? Director { get; set; }
    public string? Cast { get; set; }
    public string? Language { get; set; }
    public string? Format { get; set; }
    public string? Country { get; set; }
    [Range(0.0, 10.0)]
    public double? Rating { get; set; }
    public string? Stills { get; set; }
    public string? AgeRating { get; set; }
    public string? TrailerUrl { get; set; }
    public DateTime? ReleaseDate { get; set; }
    public int? Year { get; set; }
    [RegularExpression("^(Draft|Published|Archived)$")]
    public string PublicationStatus { get; set; } = "Draft";
}
