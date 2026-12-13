using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Claims;
using System.Data;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;
using PokazTiney.Api.Validation;

namespace PokazTiney.Api.Controllers;

public record RequestDecision(string? Reason);
public record EquipmentAssignmentRequest(int? KitNumber);
public record RequestTimeProposal(string? DesiredDate);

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
            var matchesRequestNumber = TryParseRequestNumber(term, out var requestedId);
            query = query.Where(r => (matchesRequestNumber && r.Id == requestedId)
                || r.ContactName.Contains(term)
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
        var items = rows.Select(r => new
        {
            r.id,
            number = FormatRequestNumber(r.id),
            r.contactName,
            r.contactPhone,
            r.contactEmail,
            r.location,
            r.locationType,
            r.eventType,
            r.desiredDate,
            r.guestsCount,
            r.status,
            r.equipmentKitNumber,
            r.estimatedPrice,
            r.createdAt
        });

        return Ok(new { items, page, pageSize, total, totalPages = (int)Math.Ceiling(total / (double)pageSize) });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var request = await _context.CorporateRequests.AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new
            {
                id = r.Id,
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
        return Ok(new { request.id, number = FormatRequestNumber(request.id), request.contactName, request.contactPhone, request.contactEmail,
            request.location, request.locationType, request.eventType, request.desiredDate, request.guestsCount,
            request.comment, request.status, request.movieId, movieTitle, request.estimatedPrice, request.createdAt,
            request.equipmentKitNumber, request.history });
    }

    private static bool TryParseRequestNumber(string value, out int requestId)
    {
        var number = value.StartsWith("ЗП-", StringComparison.OrdinalIgnoreCase) ? value[3..] : value;
        return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out requestId);
    }

    private static string FormatRequestNumber(int requestId) => $"ЗП-{requestId:D4}";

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

    [HttpPost("{id:int}/propose-time")]
    public async Task<IActionResult> ProposeTime(int id, RequestTimeProposal? proposal, CancellationToken ct)
    {
        if (!DateTime.TryParseExact(proposal?.DesiredDate, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var proposedDate)
            || !CorporateRequestDateValidator.IsInFuture(proposedDate, DateTime.UtcNow))
            return BadRequest("Вкажіть майбутні дату й час пропозиції.");

        var request = await _context.CorporateRequests.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (request is null) return NotFound();
        if (request.Status is RequestStatus.Confirmed or RequestStatus.Rejected)
            return Conflict("Для заявки вже прийнято остаточне рішення.");

        var formattedDate = proposedDate.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
        var change = $"Запропоновано інший час: {formattedDate} (Europe/Kyiv)";
        _context.RequestStatusHistory.Add(new RequestStatusHistory
        {
            RequestId = request.Id,
            PreviousStatus = request.Status,
            Status = request.Status,
            Reason = change,
            ChangedByUserId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null,
            ChangedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(ct);

        var template = EmailTemplates.RequestTimeProposal(request.ContactName, request.Id, formattedDate);
        var emailQueued = await _emailSender.SendAsync(request.ContactEmail, template.Subject, template.Html, ct);
        return Ok(new { id = request.Id, proposedDate, emailQueued });
    }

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

        var emailQueued = await SendDecisionEmailAsync(request, nextStatus, reason, ct);
        return Ok(new
        {
            id = request.Id,
            status = request.Status.ToString(),
            decisionReason = nextStatus == RequestStatus.Rejected ? reason?.Trim() : null,
            emailQueued
        });
    }

    private Task<bool> SendDecisionEmailAsync(CorporateRequest request, RequestStatus status, string? reason, CancellationToken ct)
    {
        var template = EmailTemplates.RequestDecision(request.ContactName, request.Id, status == RequestStatus.Rejected, reason);
        return _emailSender.SendAsync(request.ContactEmail, template.Subject, template.Html, ct);
    }
}
