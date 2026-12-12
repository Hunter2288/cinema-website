using System.Security.Claims;
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Controllers;

public record HoldSeatRequest(int SessionId, string SeatNumber, string HoldToken);
public record ReleaseSeatHoldsRequest(int SessionId, string? SeatNumber, string HoldToken);

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "AuthenticatedUsers")]
public class TicketsController : ControllerBase
{
    private readonly AppDbContext _context;

    public TicketsController(AppDbContext context)
    {
        _context = context;
    }

    // GET: api/tickets?sessionId=3
    [HttpGet]
    public async Task<IActionResult> GetTickets([FromQuery] int? sessionId, [FromQuery] int? userId, CancellationToken cancellationToken)
    {
        await TicketHolds.ExpireAsync(_context, cancellationToken);

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
            return Unauthorized();
        if (userId.HasValue && userId.Value != currentUserId)
            return Forbid();

        var query = _context.Tickets.AsNoTracking().Where(t => t.UserId == currentUserId);
        if (sessionId.HasValue) query = query.Where(t => t.SessionId == sessionId.Value);

        var list = await query
            .OrderByDescending(t => t.Id)
            .Select(t => new
            {
                t.Id,
                t.SessionId,
                t.UserId,
                t.SeatNumber,
                Status = t.Status.ToString(),
                t.OrderNumber,
                t.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(list);
    }

    // Public seat availability contains no ticket, order, or user identifiers.
    [AllowAnonymous]
    [HttpGet("availability")]
    public async Task<IActionResult> GetAvailability([FromQuery] int? sessionId, [FromQuery] string? holdToken, CancellationToken cancellationToken)
    {
        await TicketHolds.ExpireAsync(_context, cancellationToken);

        var query = _context.Tickets.AsNoTracking().Where(t => t.Status != TicketStatus.Cancelled);
        if (sessionId.HasValue) query = query.Where(t => t.SessionId == sessionId.Value);

        var availability = await query
            .Select(t => new { t.SessionId, t.SeatNumber, Status = t.Status.ToString(), heldByYou = false, expiresAt = (DateTime?)null })
            .ToListAsync(cancellationToken);
        var holds = _context.SeatHolds.AsNoTracking().Where(h => h.ExpiresAt > DateTime.UtcNow);
        if (sessionId.HasValue) holds = holds.Where(h => h.SessionId == sessionId.Value);
        return Ok(availability.Concat(await holds.Select(h => new
        {
            h.SessionId,
            h.SeatNumber,
            Status = TicketStatus.Pending.ToString(),
            heldByYou = h.HoldToken == holdToken,
            expiresAt = (DateTime?)h.ExpiresAt
        }).ToListAsync(cancellationToken)));
    }

    [AllowAnonymous]
    [HttpPost("holds")]
    public async Task<IActionResult> Hold(HoldSeatRequest dto, CancellationToken ct)
    {
        await TicketHolds.ExpireAsync(_context, ct);
        if (!Guid.TryParse(dto.HoldToken, out _)) return BadRequest("Некоректний токен утримання місця.");
        if (!TicketHolds.TryParseSeat(dto.SeatNumber, out _, out _)) return BadRequest("Некоректний номер місця.");
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var session = await _context.Sessions.FirstOrDefaultAsync(s => s.Id == dto.SessionId, ct);
        if (session is null || session.StartTime <= DateTime.UtcNow) return BadRequest("Сеанс недоступний для бронювання.");

        var occupied = await _context.Tickets.AnyAsync(t => t.SessionId == dto.SessionId
            && t.SeatNumber == dto.SeatNumber && t.Status != TicketStatus.Cancelled, ct);
        if (occupied) return Conflict("Місце вже заброньовано або оплачено.");

        var existing = await _context.SeatHolds.FirstOrDefaultAsync(h => h.SessionId == dto.SessionId && h.SeatNumber == dto.SeatNumber, ct);
        if (existing is not null)
        {
            if (existing.HoldToken != dto.HoldToken) return Conflict("\u041c\u0456\u0441\u0446\u0435 \u0432\u0436\u0435 \u0443\u0442\u0440\u0438\u043c\u0443\u0454 \u0456\u043d\u0448\u0438\u0439 \u0433\u043b\u044f\u0434\u0430\u0447.");
            await transaction.CommitAsync(ct);
            return Ok(new { expiresAt = existing.ExpiresAt });
        }

        var now = DateTime.UtcNow;
        _context.SeatHolds.Add(new SeatHold
        {
            SessionId = dto.SessionId,
            SeatNumber = dto.SeatNumber,
            HoldToken = dto.HoldToken,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(TicketHolds.Minutes)
        });
        try { await _context.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict("Місце щойно утримав інший глядач."); }
        await transaction.CommitAsync(ct);
        return Ok(new { expiresAt = now.AddMinutes(TicketHolds.Minutes) });
    }

    [AllowAnonymous]
    [HttpPost("holds/release")]
    public async Task<IActionResult> Release(ReleaseSeatHoldsRequest dto, CancellationToken ct)
    {
        if (!Guid.TryParse(dto.HoldToken, out _)) return BadRequest("Некоректний токен утримання місця.");
        var query = _context.SeatHolds.Where(h => h.SessionId == dto.SessionId && h.HoldToken == dto.HoldToken);
        if (!string.IsNullOrWhiteSpace(dto.SeatNumber)) query = query.Where(h => h.SeatNumber == dto.SeatNumber);
        await query.ExecuteDeleteAsync(ct);
        return NoContent();
    }
}
