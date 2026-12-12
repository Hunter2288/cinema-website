using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Encodings.Web;
using PokazTiney.Api.Data;
using PokazTiney.Api.DTOs;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Controllers;

public record MovieStatusUpdateRequest(List<int> MovieIds, string Status);
public record MovieIdsRequest(List<int> MovieIds);

[ApiController]
[Route("api/[controller]")]
public class MoviesController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;

    public MoviesController(AppDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    // GET: api/movies
    [HttpGet]
    public async Task<ActionResult<IEnumerable<MovieDto>>> GetMovies(CancellationToken cancellationToken)
    {
        var movies = await _context.Movies
            .AsNoTracking()
            .Where(m => m.PublicationStatus == "Published")
            .Select(m => new MovieDto
            {
                Id = m.Id,
                Title = m.Title,
                Description = m.Description,
                Genre = m.Genre,
                DurationMinutes = m.DurationMinutes,
                PosterUrl = m.PosterUrl,
                BackdropUrl = m.BackdropUrl,
                TrailerUrl = m.TrailerUrl,
                Rating = m.Rating,
                ReleaseDate = m.ReleaseDate,
                Director = m.Director,
                Cast = m.Cast,
                Language = m.Language,
                Format = m.Format,
                AgeRating = m.AgeRating,
                Country = m.Country,
                Year = m.Year,
                Stills = m.Stills,
                PublicationStatus = m.PublicationStatus
            })
            .ToListAsync(cancellationToken);

        return Ok(movies);
    }

    // GET: api/movies/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<MovieDto>> GetMovie(int id, CancellationToken cancellationToken)
    {
        var movie = await _context.Movies
            .AsNoTracking()
            .Where(m => m.Id == id && m.PublicationStatus == "Published")
            .Select(m => new MovieDto
            {
                Id = m.Id,
                Title = m.Title,
                Description = m.Description,
                Genre = m.Genre,
                DurationMinutes = m.DurationMinutes,
                PosterUrl = m.PosterUrl,
                BackdropUrl = m.BackdropUrl,
                TrailerUrl = m.TrailerUrl,
                Rating = m.Rating,
                ReleaseDate = m.ReleaseDate,
                Director = m.Director,
                Cast = m.Cast,
                Language = m.Language,
                Format = m.Format,
                AgeRating = m.AgeRating,
                Country = m.Country,
                Year = m.Year,
                Stills = m.Stills,
                PublicationStatus = m.PublicationStatus
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (movie is null)
            return NotFound();

        return Ok(movie);
    }

    [HttpGet("{id:int}/share")]
    public async Task<IActionResult> Share(int id, CancellationToken ct)
    {
        var movie = await _context.Movies.AsNoTracking()
            .Where(item => item.Id == id && item.PublicationStatus == "Published")
            .Select(item => new { item.Title, item.Description, item.PosterUrl, item.BackdropUrl })
            .FirstOrDefaultAsync(ct);
        if (movie is null) return NotFound();

        var frontendBaseUrl = (_configuration["Email:FrontendBaseUrl"] ?? "http://localhost:5500").TrimEnd('/');
        var filmUrl = $"{frontendBaseUrl}/film.html?id={id}";
        var imageUrl = movie.PosterUrl ?? movie.BackdropUrl;
        if (!string.IsNullOrWhiteSpace(imageUrl)
            && !Uri.TryCreate(imageUrl, UriKind.Absolute, out _))
            imageUrl = new Uri(new Uri(frontendBaseUrl + "/"), imageUrl.TrimStart('/')).AbsoluteUri;

        var nextSession = await _context.Sessions.AsNoTracking()
            .Where(session => session.MovieId == id && session.StartTime > DateTime.UtcNow)
            .OrderBy(session => session.StartTime)
            .Select(session => (DateTime?)session.StartTime)
            .FirstOrDefaultAsync(ct);
        var description = movie.Description ?? string.Empty;
        if (nextSession.HasValue)
            description += $" Найближчий сеанс: {nextSession.Value:dd.MM.yyyy HH:mm}.";

        var safeTitle = HtmlEncoder.Default.Encode(movie.Title);
        var safeDescription = HtmlEncoder.Default.Encode(description);
        var safeUrl = HtmlEncoder.Default.Encode(filmUrl);
        var safeImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? "" : HtmlEncoder.Default.Encode(imageUrl);
        var imageMeta = safeImageUrl.Length == 0 ? "" : $"<meta property=\"og:image\" content=\"{safeImageUrl}\"><meta name=\"twitter:image\" content=\"{safeImageUrl}\">";
        var html = $"<!doctype html><html lang=\"uk\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>{safeTitle} — Показ тіней</title><meta name=\"description\" content=\"{safeDescription}\"><meta property=\"og:type\" content=\"video.movie\"><meta property=\"og:title\" content=\"{safeTitle}\"><meta property=\"og:description\" content=\"{safeDescription}\"><meta property=\"og:url\" content=\"{safeUrl}\"><meta name=\"twitter:card\" content=\"summary_large_image\">{imageMeta}</head><body><p>Відкриваємо сторінку фільму… <a href=\"{safeUrl}\">Перейти до фільму</a></p><script>location.replace({System.Text.Json.JsonSerializer.Serialize(filmUrl)});</script></body></html>";
        return Content(html, "text/html; charset=utf-8");
    }

    // GET: api/movies/admin?search=&genre=&status=&page=1&pageSize=10
    [HttpGet("admin")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> GetAdminMovies(
        [FromQuery] string? search, [FromQuery] string? genre, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _context.Movies.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(m => m.Title.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(genre)) query = query.Where(m => m.Genre == genre);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(m => m.PublicationStatus == status);

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(m => m.Title).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(m => new
            {
                movie = new MovieDto
                {
                    Id = m.Id, Title = m.Title, Description = m.Description, Genre = m.Genre,
                    DurationMinutes = m.DurationMinutes, PosterUrl = m.PosterUrl, BackdropUrl = m.BackdropUrl,
                    TrailerUrl = m.TrailerUrl, Rating = m.Rating, ReleaseDate = m.ReleaseDate,
                    Director = m.Director, Cast = m.Cast, Language = m.Language, Format = m.Format,
                    AgeRating = m.AgeRating, Country = m.Country, Year = m.Year, Stills = m.Stills,
                    PublicationStatus = m.PublicationStatus
                },
                sessionCount = m.Sessions.Count,
                activeBookingCount = m.Sessions.SelectMany(s => s.Tickets).Count(t => t.Status != TicketStatus.Cancelled)
            }).ToListAsync(ct);

        var genres = await _context.Movies.AsNoTracking().Select(m => m.Genre).Distinct().OrderBy(g => g).ToListAsync(ct);
        return Ok(new { items, total, page, pageSize, totalPages = (int)Math.Ceiling(total / (double)pageSize), genres });
    }

    [HttpGet("admin/{id:int}")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> GetAdminMovie(int id, CancellationToken ct)
    {
        var movie = await _context.Movies.AsNoTracking().Where(m => m.Id == id)
            .Select(m => new MovieDto
            {
                Id = m.Id, Title = m.Title, Description = m.Description, Genre = m.Genre,
                DurationMinutes = m.DurationMinutes, PosterUrl = m.PosterUrl, BackdropUrl = m.BackdropUrl,
                TrailerUrl = m.TrailerUrl, Rating = m.Rating, ReleaseDate = m.ReleaseDate,
                Director = m.Director, Cast = m.Cast, Language = m.Language, Format = m.Format,
                AgeRating = m.AgeRating, Country = m.Country, Year = m.Year, Stills = m.Stills,
                PublicationStatus = m.PublicationStatus
            }).FirstOrDefaultAsync(ct);
        return movie is null ? NotFound() : Ok(movie);
    }

    // POST: api/movies/admin/status
    [HttpPost("admin/status")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> UpdateStatuses(MovieStatusUpdateRequest dto, CancellationToken ct)
    {
        var validStatuses = new[] { "Draft", "Published", "Archived" };
        var ids = dto.MovieIds?.Distinct().ToList() ?? new List<int>();
        if (ids.Count == 0 || ids.Count > 100 || !validStatuses.Contains(dto.Status))
            return BadRequest("Виберіть фільми та коректний статус.");

        var movies = await _context.Movies.Where(m => ids.Contains(m.Id)).ToListAsync(ct);
        if (movies.Count != ids.Count) return NotFound("Один або кілька фільмів не знайдені.");
        foreach (var movie in movies) movie.PublicationStatus = dto.Status;
        await _context.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("admin/delete")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> DeleteMovies(MovieIdsRequest dto, CancellationToken ct)
    {
        var ids = dto.MovieIds?.Distinct().ToList() ?? new List<int>();
        if (ids.Count == 0 || ids.Count > 100) return BadRequest("Виберіть від 1 до 100 фільмів.");
        var movies = await _context.Movies.Where(m => ids.Contains(m.Id)).ToListAsync(ct);
        if (movies.Count != ids.Count) return NotFound("Один або кілька фільмів не знайдені.");
        if (await _context.Sessions.AnyAsync(s => ids.Contains(s.MovieId), ct))
            return Conflict("Фільми із сеансами не можна видалити. Перемістіть їх в архів.");
        _context.Movies.RemoveRange(movies);
        await _context.SaveChangesAsync(ct);
        return NoContent();
    }

    // POST: api/movies
    [HttpPost]
    [Authorize(Policy = "Administrators")]
    public async Task<ActionResult<MovieDto>> CreateMovie(CreateMovieDto dto, CancellationToken cancellationToken)
    {
        var movie = new Movie
        {
            Title = dto.Title,
            Description = dto.Description,
            Genre = dto.Genre,
            DurationMinutes = dto.DurationMinutes,
            PosterUrl = dto.PosterUrl,
            BackdropUrl = dto.BackdropUrl,
            Director = dto.Director,
            Cast = dto.Cast,
            Language = dto.Language,
            Format = dto.Format,
            Country = dto.Country,
            Rating = dto.Rating,
            Stills = dto.Stills,
            AgeRating = dto.AgeRating,
            TrailerUrl = dto.TrailerUrl,
            ReleaseDate = dto.ReleaseDate,
            Year = dto.Year,
            PublicationStatus = dto.PublicationStatus
        };

        _context.Movies.Add(movie);
        await _context.SaveChangesAsync(cancellationToken);

        var result = new MovieDto
        {
            Id = movie.Id,
            Title = movie.Title,
            Description = movie.Description,
            Genre = movie.Genre,
            DurationMinutes = movie.DurationMinutes,
            PosterUrl = movie.PosterUrl,
            BackdropUrl = movie.BackdropUrl,
            Director = movie.Director,
            Cast = movie.Cast,
            Language = movie.Language,
            Format = movie.Format,
            Country = movie.Country,
            Rating = movie.Rating,
            Stills = movie.Stills,
            AgeRating = movie.AgeRating,
            TrailerUrl = movie.TrailerUrl,
            ReleaseDate = movie.ReleaseDate,
            Year = movie.Year,
            PublicationStatus = movie.PublicationStatus
        };

        return CreatedAtAction(nameof(GetAdminMovie), new { id = movie.Id }, result);
    }

    // PUT: api/movies/5
    [HttpPut("{id:int}")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> UpdateMovie(int id, UpdateMovieDto dto, CancellationToken cancellationToken)
    {
        var movie = await _context.Movies.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

        if (movie is null)
            return NotFound();

        movie.Title = dto.Title;
        movie.Description = dto.Description;
        movie.Genre = dto.Genre;
        movie.DurationMinutes = dto.DurationMinutes;
        movie.PosterUrl = dto.PosterUrl;
        movie.BackdropUrl = dto.BackdropUrl;
        movie.Director = dto.Director;
        movie.Cast = dto.Cast;
        movie.Language = dto.Language;
        movie.Format = dto.Format;
        movie.Country = dto.Country;
        movie.Rating = dto.Rating;
        movie.Stills = dto.Stills;
        movie.AgeRating = dto.AgeRating;
        movie.TrailerUrl = dto.TrailerUrl;
        movie.ReleaseDate = dto.ReleaseDate;
        movie.Year = dto.Year;
        if (dto.PublicationStatus is not null) movie.PublicationStatus = dto.PublicationStatus;

        await _context.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // DELETE: api/movies/5
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> DeleteMovie(int id, CancellationToken cancellationToken)
    {
        var movie = await _context.Movies.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

        if (movie is null)
            return NotFound();

        if (await _context.Sessions.AnyAsync(s => s.MovieId == id, cancellationToken))
            return Conflict("Фільм із сеансами не можна видалити. Перемістіть його в архів.");

        _context.Movies.Remove(movie);
        await _context.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}
