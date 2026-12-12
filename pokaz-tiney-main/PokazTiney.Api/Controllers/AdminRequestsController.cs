using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Data;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;
using System.Text.Encodings.Web;

namespace PokazTiney.Api.Controllers;

public record RequestDecision(string? Reason);
public record EquipmentAssignmentRequest(int? KitNumber);

[ApiController]
[Authorize(Policy = "RequestManagers")]
[Route("api/admin/requests")]
public class AdminRequestsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IEmailSender _emailSender;

    public AdminRequestsController(AppDbContext context, IEmailSender emailSender)
    {
        _context = context;
        _emailSender = emailSender;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("page має бути не менше 1, а pageSize — від 1 до 100.");

        var query = _context.CorporateRequests.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<RequestStatus>(status, true, out var parsedStatus))
                return BadRequest("Невідомий статус заявки.");
            query = query.Where(r => r.Status == parsedStatus);
        }

        if (from.HasValue) query = query.Where(r => r.DesiredDate >= from.Value);
        if (to.HasValue) query = query.Where(r => r.DesiredDate < to.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r => r.ContactName.Contains(term)
                || r.ContactEmail.Contains(term)
                || r.ContactPhone.Contains(term)
                || r.Location.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new
            {
                id = r.Id,
                number = "ЗП-" + r.Id.ToString(),
                contactName = r.ContactName,
                contactPhone = r.ContactPhone,
                contactEmail = r.ContactEmail,
                location = r.Location,
                locationType = r.LocationType,
                eventType = r.EventType,
                desiredDate = r.DesiredDate,
                guestsCount = r.GuestsCount,
                status = r.Status.ToString(),
                equipmentKitNumber = r.EquipmentKitNumber,
                estimatedPrice = r.EstimatedPrice,
                createdAt = r.CreatedAt
            }).ToListAsync(ct);

        return Ok(new { items = rows, page, pageSize, total, totalPages = (int)Math.Ceiling(total / (double)pageSize) });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var request = await _context.CorporateRequests.AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new
            {
                id = r.Id,
                number = "ЗП-" + r.Id.ToString(),
                contactName = r.ContactName,
                contactPhone = r.ContactPhone,
                contactEmail = r.ContactEmail,
                location = r.Location,
                locationType = r.LocationType,
                eventType = r.EventType,
                desiredDate = r.DesiredDate,
                guestsCount = r.GuestsCount,
                comment = r.Comment,
                status = r.Status.ToString(),
                equipmentKitNumber = r.EquipmentKitNumber,
                movieId = r.MovieId,
                estimatedPrice = r.EstimatedPrice,
                createdAt = r.CreatedAt,
                history = r.StatusHistory.OrderByDescending(h => h.ChangedAt)
                    .Select(h => new { previousStatus = h.PreviousStatus.HasValue ? h.PreviousStatus.Value.ToString() : null,
                        status = h.Status.ToString(), reason = h.Reason, changedByUserId = h.ChangedByUserId, changedAt = h.ChangedAt })
            }).FirstOrDefaultAsync(ct);

        if (request is null) return NotFound();
        var movieTitle = request.movieId.HasValue
            ? await _context.Movies.Where(m => m.Id == request.movieId.Value).Select(m => m.Title).FirstOrDefaultAsync(ct)
            : null;
        return Ok(new { request.id, request.number, request.contactName, request.contactPhone, request.contactEmail,
            request.location, request.locationType, request.eventType, request.desiredDate, request.guestsCount,
            request.comment, request.status, request.movieId, movieTitle, request.estimatedPrice, request.createdAt,
            request.equipmentKitNumber, request.history });
    }

    [HttpGet("{id:int}/equipment")]
    public async Task<IActionResult> EquipmentAvailability(int id, CancellationToken ct)
    {
        var request = await _context.CorporateRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (request is null) return NotFound();

        var reservedKits = await _context.CorporateRequests.AsNoTracking()
            .Where(r => r.Id != id && r.DesiredDate == request.DesiredDate
                && r.Status != RequestStatus.Rejected && r.EquipmentKitNumber.HasValue)
            .Select(r => r.EquipmentKitNumber!.Value).ToListAsync(ct);
        return Ok(Enumerable.Range(1, 3).Select(n => new
        {
            kitNumber = n,
            available = n == request.EquipmentKitNumber || !reservedKits.Contains(n),
            assignedToThisRequest = n == request.EquipmentKitNumber
        }));
    }

    [HttpPut("{id:int}/equipment")]
    public async Task<IActionResult> AssignEquipment(int id, EquipmentAssignmentRequest assignment, CancellationToken ct)
    {
        if (assignment.KitNumber is < 1 or > 3) return BadRequest("Оберіть комплект обладнання від 1 до 3 або очистьте поле.");

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await _context.CorporateRequests.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (request is null) return NotFound();
        if (request.Status == RequestStatus.Rejected) return Conflict("Відхиленій заявці не можна призначити обладнання.");

        if (request.Status == RequestStatus.Confirmed && assignment.KitNumber != request.EquipmentKitNumber)
            return Conflict("Для підтвердженої заявки призначений комплект змінити не можна.");

        if (assignment.KitNumber.HasValue && await _context.CorporateRequests.AnyAsync(r =>
                r.Id != id && r.DesiredDate == request.DesiredDate
                && r.Status != RequestStatus.Rejected && r.EquipmentKitNumber == assignment.KitNumber, ct))
            return Conflict("Цей комплект уже призначено іншій заявці на той самий час.");

        request.EquipmentKitNumber = assignment.KitNumber;
        await _context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new { id = request.Id, equipmentKitNumber = request.EquipmentKitNumber });
    }

    [HttpPost("{id:int}/confirm")]
    public Task<IActionResult> Confirm(int id, CancellationToken ct) =>
        ChangeStatus(id, RequestStatus.Confirmed, null, ct);

    [HttpPost("{id:int}/reject")]
    public Task<IActionResult> Reject(int id, RequestDecision? decision, CancellationToken ct) =>
        ChangeStatus(id, RequestStatus.Rejected, decision?.Reason, ct);

    private async Task<IActionResult> ChangeStatus(int id, RequestStatus nextStatus, string? reason, CancellationToken ct)
    {
        if (nextStatus == RequestStatus.Rejected && string.IsNullOrWhiteSpace(reason))
            return BadRequest("Для відхилення заявки вкажіть причину.");

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await _context.CorporateRequests.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (request is null) return NotFound();
        if (request.Status is RequestStatus.Confirmed or RequestStatus.Rejected)
            return Conflict("Для заявки вже прийнято остаточне рішення.");

        if (nextStatus == RequestStatus.Confirmed && !request.EquipmentKitNumber.HasValue)
            return Conflict("Перед підтвердженням заявки призначте доступний комплект обладнання.");

        if (nextStatus == RequestStatus.Confirmed && await _context.CorporateRequests.AnyAsync(r =>
                r.Id != request.Id && r.Status == RequestStatus.Confirmed
                && r.DesiredDate == request.DesiredDate
                && r.LocationType == request.LocationType && r.Location == request.Location, ct))
            return Conflict("На цю дату й час локація вже зайнята іншою підтвердженою заявкою.");

        var previousStatus = request.Status;
        request.Status = nextStatus;
        _context.RequestStatusHistory.Add(new RequestStatusHistory
        {
            RequestId = request.Id,
            PreviousStatus = previousStatus,
            Status = nextStatus,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            ChangedByUserId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null,
            ChangedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var emailSent = await SendDecisionEmailAsync(request, nextStatus, reason, ct);
        return Ok(new
        {
            id = request.Id,
            status = request.Status.ToString(),
            decisionReason = nextStatus == RequestStatus.Rejected ? reason?.Trim() : null,
            emailSent
        });
    }

    private Task<bool> SendDecisionEmailAsync(CorporateRequest request, RequestStatus status, string? reason, CancellationToken ct)
    {
        var rejected = status == RequestStatus.Rejected;
        var safeName = HtmlEncoder.Default.Encode(request.ContactName);
        var safeNumber = $"ЗП-{request.Id:D4}";
        var safeReason = string.IsNullOrWhiteSpace(reason) ? "" : $"<p><b>Причина:</b> {HtmlEncoder.Default.Encode(reason)}</p>";
        var html = $"<p>Вітаємо, {safeName}!</p><p>Вашу заявку {safeNumber} на мобільний показ {(rejected ? "відхилено" : "підтверджено")}.</p>{safeReason}<p>Команда «Показ тіней»</p>";
        var subject = $"Заявка {safeNumber}: {(rejected ? "відхилена" : "підтверджена")}";
        return _emailSender.SendAsync(request.ContactEmail, subject, html, ct);
    }
}
