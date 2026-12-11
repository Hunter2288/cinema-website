using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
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
    public async Task<IActionResult> GetAvailability([FromQuery] int? sessionId, CancellationToken cancellationToken)
    {
        await TicketHolds.ExpireAsync(_context, cancellationToken);

        var query = _context.Tickets.AsNoTracking().Where(t => t.Status != TicketStatus.Cancelled);
        if (sessionId.HasValue) query = query.Where(t => t.SessionId == sessionId.Value);

        var availability = await query
            .Select(t => new { t.SessionId, t.SeatNumber, Status = t.Status.ToString() })
            .ToListAsync(cancellationToken);
        return Ok(availability);
    }
}