using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Data;
using PokazTiney.Api.DTOs;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SessionsController : ControllerBase
{
    private readonly AppDbContext _context;

    public SessionsController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/sessions
    // GET: api/sessions?movieId=3
    [HttpGet]
    public async Task<ActionResult<IEnumerable<SessionDto>>> GetSessions(
        [FromQuery] int? movieId,
        CancellationToken cancellationToken)
    {
        var query = _context.Sessions.AsNoTracking().Where(s => s.Movie.PublicationStatus == "Published");

        if (movieId.HasValue)
            query = query.Where(s => s.MovieId == movieId.Value);

        var sessions = await query
            .OrderBy(s => s.StartTime)
            .Select(s => new SessionDto
            {
                Id = s.Id,
                MovieId = s.MovieId,
                MovieTitle = s.Movie.Title,
                MovieGenre = s.Movie.Genre,
                MovieDurationMinutes = s.Movie.DurationMinutes,
                MoviePosterUrl = s.Movie.PosterUrl,
                MovieFormat = s.Movie.Format,
                MovieAgeRating = s.Movie.AgeRating,
                StartTime = s.StartTime,
                Hall = s.Hall,
                Location = s.Location,
                Price = s.Price,
                PaidTicketCount = 0
            })
            .ToListAsync(cancellationToken);

        return Ok(sessions);
    }

    // GET: api/sessions/admin?from=2026-12-01&to=2027-01-01
    [HttpGet("admin")]
    [Authorize(Policy = "Administrators")]
    public async Task<ActionResult<IEnumerable<SessionDto>>> GetAdminSessions(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken cancellationToken)
    {
        var query = _context.Sessions.AsNoTracking();
        if (from.HasValue)
            query = query.Where(s => s.StartTime >= from.Value);
        if (to.HasValue)
            query = query.Where(s => s.StartTime < to.Value);

        var sessions = await query.OrderBy(s => s.StartTime)
            .Select(s => new SessionDto
            {
                Id = s.Id,
                MovieId = s.MovieId,
                MovieTitle = s.Movie.Title,
                MovieGenre = s.Movie.Genre,
                MovieDurationMinutes = s.Movie.DurationMinutes,
                MoviePosterUrl = s.Movie.PosterUrl,
                MovieFormat = s.Movie.Format,
                MovieAgeRating = s.Movie.AgeRating,
                StartTime = s.StartTime,
                Hall = s.Hall,
                Location = s.Location,
                Price = s.Price,
                PaidTicketCount = s.Tickets.Count(t => t.Status == TicketStatus.Paid)
            })
            .ToListAsync(cancellationToken);

        return Ok(sessions);
    }

    // GET: api/sessions/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<SessionDto>> GetSession(int id, CancellationToken cancellationToken)
    {
        var session = await _context.Sessions
            .AsNoTracking()
            .Where(s => s.Id == id && s.Movie.PublicationStatus == "Published")
            .Select(s => new SessionDto
            {
                Id = s.Id,
                MovieId = s.MovieId,
                MovieTitle = s.Movie.Title,
                MovieGenre = s.Movie.Genre,
                MovieDurationMinutes = s.Movie.DurationMinutes,
                MoviePosterUrl = s.Movie.PosterUrl,
                MovieFormat = s.Movie.Format,
                MovieAgeRating = s.Movie.AgeRating,
                StartTime = s.StartTime,
                Hall = s.Hall,
                Location = s.Location,
                Price = s.Price
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (session is null)
            return NotFound();

        return Ok(session);
    }

    // POST: api/sessions
    [HttpPost]
    [Authorize(Policy = "Administrators")]
    public async Task<ActionResult<SessionDto>> CreateSession(CreateSessionDto dto, CancellationToken cancellationToken)
    {
        var hall = dto.Hall.Trim();
        var hallIsBooked = await _context.Sessions.AnyAsync(
            s => s.Hall.ToLower() == hall.ToLower() && s.StartTime == dto.StartTime,
            cancellationToken);
        if (hallIsBooked)
            return Conflict("У цьому залі вже є сеанс на цей час.");

        var movieExists = await _context.Movies.AnyAsync(m => m.Id == dto.MovieId, cancellationToken);
        if (!movieExists)
            return BadRequest($"Movie with id {dto.MovieId} does not exist.");

        var session = new Session
        {
            MovieId = dto.MovieId,
            StartTime = dto.StartTime,
            Hall = hall,
            Location = dto.Location.Trim(),
            Price = dto.Price
        };

        _context.Sessions.Add(session);
        await _context.SaveChangesAsync(cancellationToken);

        var movie = await _context.Movies.FirstAsync(m => m.Id == dto.MovieId, cancellationToken);

        var result = new SessionDto
        {
            Id = session.Id,
            MovieId = session.MovieId,
            MovieTitle = movie.Title,
            MovieGenre = movie.Genre,
            MovieDurationMinutes = movie.DurationMinutes,
            MoviePosterUrl = movie.PosterUrl,
            MovieFormat = movie.Format,
            MovieAgeRating = movie.AgeRating,
            StartTime = session.StartTime,
            Hall = session.Hall,
            Location = session.Location,
            Price = session.Price,
            PaidTicketCount = 0
        };

        return CreatedAtAction(nameof(GetSession), new { id = session.Id }, result);
    }

    // PUT: api/sessions/5
    [HttpPut("{id:int}")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> UpdateSession(int id, UpdateSessionDto dto, CancellationToken cancellationToken)
    {
        var session = await _context.Sessions.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (session is null)
            return NotFound();

        var hall = dto.Hall.Trim();
        var hallIsBooked = await _context.Sessions.AnyAsync(
            s => s.Id != id && s.Hall.ToLower() == hall.ToLower() && s.StartTime == dto.StartTime,
            cancellationToken);
        if (hallIsBooked)
            return Conflict("У цьому залі вже є сеанс на цей час.");

        var movieExists = await _context.Movies.AnyAsync(m => m.Id == dto.MovieId, cancellationToken);
        if (!movieExists)
            return BadRequest($"Movie with id {dto.MovieId} does not exist.");

        session.MovieId = dto.MovieId;
        session.StartTime = dto.StartTime;
        session.Hall = hall;
        session.Location = dto.Location.Trim();
        session.Price = dto.Price;

        await _context.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // DELETE: api/sessions/5
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> DeleteSession(int id, CancellationToken cancellationToken)
    {
        var session = await _context.Sessions.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (session is null)
            return NotFound();

        _context.Sessions.Remove(session);
        await _context.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}
