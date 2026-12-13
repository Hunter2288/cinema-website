using System.Security.Claims;
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;
using PokazTiney.Api.Validation;
using PokazTiney.Api.Services;

namespace PokazTiney.Api.Controllers;

public static class TicketHolds
{
    public const int Minutes = 10;
    public const int MaxOrderSeats = 8;
    public const decimal FeeRate = 0.05m;
    public const int Rows = 5, SeatsPerRow = 8, VipRow = 5;

    public static string? ValidateOrderSeatCount(int count) => count switch
    {
        <= 0 => "Оберіть хоча б одне місце.",
        > MaxOrderSeats => $"За одне замовлення можна обрати не більше {MaxOrderSeats} місць.",
        _ => null
    };

    public static decimal CalculateSeatPrice(decimal sessionPrice, int row) =>
        row == VipRow ? sessionPrice * 1.5m : sessionPrice;

    public static DateTime ExpirationCutoff(DateTime now) => now.AddMinutes(-Minutes);
    public static bool IsExpired(DateTime createdAt, DateTime now) => createdAt <= ExpirationCutoff(now);

    // Усі неоплачені бронювання звільняють місце через 10 хвилин незалежно від способу оплати.
    public static async Task<int> ExpireAsync(AppDbContext db, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var cutoff = ExpirationCutoff(now);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var ticketIds = await db.Tickets.AsNoTracking()
            .Where(t => t.Status == TicketStatus.Pending && t.CreatedAt <= cutoff)
            .Select(t => t.Id).ToListAsync(ct);
        if (ticketIds.Count > 0)
        {
            db.TicketStatusHistory.AddRange(ticketIds.Select(id => new TicketStatusHistory
            {
                TicketId = id,
                PreviousStatus = TicketStatus.Pending,
                Status = TicketStatus.Cancelled,
                Reason = "Reservation hold expired after 10 minutes.",
                ChangedAt = now
            }));
            await db.SaveChangesAsync(ct);
        }

        var expiredTickets = ticketIds.Count == 0 ? 0 : await db.Tickets
            .Where(t => ticketIds.Contains(t.Id) && t.Status == TicketStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TicketStatus.Cancelled), ct);
        var expiredHolds = await db.SeatHolds.Where(h => h.ExpiresAt <= now).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return expiredTickets + expiredHolds;
    }

    public static bool TryParseSeat(string? code, out int row, out int seat)
    {
        row = 0;
        seat = 0;
        var parts = (code ?? "").Split('-');
        return parts.Length == 2
            && int.TryParse(parts[0], out row) && int.TryParse(parts[1], out seat)
            && row >= 1 && row <= Rows && seat >= 1 && seat <= SeatsPerRow;
    }
}

public record CreateOrderRequest(int SessionId, List<string> Seats, int? UserId, string Email, string Phone, string? HoldToken = null);
public record PayRequest(string Method, string? Email, string? AccessEmail);
public record PromoRequest(string Code, string? Email);
public record CancelOrderRequest(string? Email);

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IEmailSender _emailSender;
    private readonly IRefundGateway _refundGateway;
    private readonly IOrderPaymentGateway _paymentGateway;

    public OrdersController(AppDbContext context, IEmailSender emailSender, IRefundGateway refundGateway, IOrderPaymentGateway paymentGateway)
    {
        _context = context;
        _emailSender = emailSender;
        _refundGateway = refundGateway;
        _paymentGateway = paymentGateway;
    }

    private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);

    private static object? Shape(List<Ticket> tickets)
    {
        if (tickets.Count == 0) return null;
        var first = tickets[0];
        var s = first.Session;
        var m = s.Movie;

        var active = tickets.Where(t => t.Status != TicketStatus.Cancelled).ToList();
        var shown = active.Count > 0 ? active : tickets;

        var sub = shown.Sum(t => t.Price);
        var disc = shown.Sum(t => t.Discount);
        var fee = Math.Round((sub - disc) * TicketHolds.FeeRate, 0, MidpointRounding.AwayFromZero);

        var onSite = shown.Any(t => t.PaymentMethod == "onsite");
        var status = active.Count == 0 ? "Cancelled"
            : active.All(t => t.Status == TicketStatus.Paid) ? "Paid"
            : onSite ? "OnSite" : "Pending";

        DateTime? expires = status == "Pending" ? Utc(first.CreatedAt.AddMinutes(TicketHolds.Minutes)) : null;

        return new
        {
            number = first.OrderNumber,
            status,
            createdAt = Utc(first.CreatedAt),
            expiresAt = expires,
            paymentMethod = first.PaymentMethod,
            paidAt = first.PaidAt.HasValue ? Utc(first.PaidAt.Value) : (DateTime?)null,
            email = first.ContactEmail,
            phone = first.ContactPhone,
            userId = first.UserId,
            session = new { id = s.Id, startTime = s.StartTime, hall = s.Hall, location = s.Location, price = s.Price },
            movie = new
            {
                id = m.Id,
                title = m.Title,
                genre = m.Genre,
                durationMinutes = m.DurationMinutes,
                ageRating = m.AgeRating,
                posterUrl = m.PosterUrl,
                trailerUrl = m.TrailerUrl,
                rating = m.Rating
            },
            seats = shown.Select(t => new { id = t.Id, code = t.SeatNumber, price = t.Price, status = t.Status.ToString() }).ToList(),
            subtotal = sub,
            discount = disc,
            fee,
            total = sub - disc + fee
        };
    }

    private async Task<bool> CanAccessOrderAsync(string number, string? guestEmail, CancellationToken ct)
    {
        var email = guestEmail?.Trim().ToLowerInvariant();
        if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
        {
            if (await _context.Tickets.AnyAsync(t => t.OrderNumber == number && t.UserId == currentUserId, ct))
                return true;

            var currentEmail = User.FindFirstValue(ClaimTypes.Name)?.ToLowerInvariant();
            if (string.IsNullOrEmpty(email) || !string.Equals(email, currentEmail, StringComparison.Ordinal))
                return false;
        }

        if (string.IsNullOrEmpty(email)) return false;
        return await _context.Tickets.AnyAsync(
            t => t.OrderNumber == number && t.ContactEmail == email && t.User.PasswordHash == "", ct);
    }

    private IActionResult OrderAccessDenied() =>
        User.Identity?.IsAuthenticated == true ? Forbid() : Unauthorized();

    private async Task<object?> BuildAsync(string number, CancellationToken ct)
    {
        var tickets = await _context.Tickets.AsNoTracking()
            .Include(t => t.Session).ThenInclude(s => s.Movie)
            .Where(t => t.OrderNumber == number)
            .OrderBy(t => t.Id)
            .ToListAsync(ct);
        return Shape(tickets);
    }

    // POST: api/orders  — утримує місця на 10 хвилин
    [HttpPost]
    public async Task<IActionResult> Create(CreateOrderRequest dto, CancellationToken ct)
    {
        await TicketHolds.ExpireAsync(_context, ct);

        var seats = (dto.Seats ?? new List<string>()).Select(s => s.Trim()).Distinct().ToList();
        var seatCountError = TicketHolds.ValidateOrderSeatCount(seats.Count);
        if (seatCountError is not null) return BadRequest(seatCountError);
        if (seats.Any(s => !TicketHolds.TryParseSeat(s, out _, out _))) return BadRequest("Некоректний номер місця.");

        var email = dto.Email?.Trim().ToLowerInvariant() ?? "";
        var phone = dto.Phone?.Trim() ?? "";
        if (!EmailAddressValidator.IsValid(email)) return BadRequest("Введіть коректний email.");
        if (phone.Length < 10) return BadRequest("Введіть коректний номер телефону.");

        var session = await _context.Sessions.FirstOrDefaultAsync(
            s => s.Id == dto.SessionId && s.Movie.PublicationStatus == "Published", ct);
        if (session is null || session.StartTime <= DateTime.UtcNow)
            return BadRequest("Сеанс недоступний для бронювання.");

        if (!string.IsNullOrWhiteSpace(dto.HoldToken) && !Guid.TryParse(dto.HoldToken, out _))
            return BadRequest("\u041d\u0435\u043a\u043e\u0440\u0435\u043a\u0442\u043d\u0438\u0439 \u0442\u043e\u043a\u0435\u043d \u0443\u0442\u0440\u0438\u043c\u0430\u043d\u043d\u044f \u043c\u0456\u0441\u0446\u044c.");
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var taken = await _context.Tickets
            .Where(t => t.SessionId == session.Id && t.Status != TicketStatus.Cancelled && seats.Contains(t.SeatNumber))
            .Select(t => t.SeatNumber)
            .ToListAsync(ct);
        if (taken.Count > 0) return Conflict("Місце вже зайняте: " + string.Join(", ", taken) + ".");

        var requestedHolds = await _context.SeatHolds.Where(h => h.SessionId == session.Id
            && seats.Contains(h.SeatNumber) && h.ExpiresAt > DateTime.UtcNow).ToListAsync(ct);
        if (requestedHolds.Any(h => h.HoldToken != dto.HoldToken))
            return Conflict("\u041e\u0434\u043d\u0435 \u0437 \u043e\u0431\u0440\u0430\u043d\u0438\u0445 \u043c\u0456\u0441\u0446\u044c \u0443\u0442\u0440\u0438\u043c\u0443\u0454 \u0456\u043d\u0448\u0438\u0439 \u0433\u043b\u044f\u0434\u0430\u0447.");
        if (!string.IsNullOrWhiteSpace(dto.HoldToken) && requestedHolds.Count != seats.Count)
            return Conflict("\u0427\u0430\u0441 \u0443\u0442\u0440\u0438\u043c\u0430\u043d\u043d\u044f \u043e\u0434\u043d\u043e\u0433\u043e \u043c\u0456\u0441\u0446\u044f \u0437\u0430\u0432\u0435\u0440\u0448\u0438\u0432\u0441\u044f. \u041e\u043d\u043e\u0432\u0456\u0442\u044c \u0441\u0445\u0435\u043c\u0443 \u0437\u0430\u043b\u0443.");

        User? user;
        if (dto.UserId.HasValue)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId)
                || currentUserId != dto.UserId.Value)
                return Forbid();

            user = await _context.Users.FirstOrDefaultAsync(u => u.Id == currentUserId, ct);
            if (user is null) return Unauthorized();
        }
        else
        {
            user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
            if (user is not null && user.PasswordHash != "")
                return Conflict("\u0426\u0435\u0439 email \u0443\u0436\u0435 \u0437\u0430\u0440\u0435\u0454\u0441\u0442\u0440\u043e\u0432\u0430\u043d\u043e. \u0423\u0432\u0456\u0439\u0434\u0456\u0442\u044c \u0432 \u0430\u043a\u0430\u0443\u043d\u0442.");

            if (user is null)
            {
                user = new User
                {
                    FirstName = email.Split('@')[0],
                    LastName = "",
                    Email = email,
                    PasswordHash = "",
                    Phone = phone,
                    Role = UserRole.Viewer
                };
                _context.Users.Add(user);
                await _context.SaveChangesAsync(ct);
            }
        }

        string number;
        do { number = "PT-" + Random.Shared.Next(100000, 1000000); }
        while (await _context.Tickets.AnyAsync(t => t.OrderNumber == number, ct));

        foreach (var code in seats)
        {
            TicketHolds.TryParseSeat(code, out var row, out _);
            _context.Tickets.Add(new Ticket
            {
                SessionId = session.Id,
                UserId = user.Id,
                SeatNumber = code,
                Status = TicketStatus.Pending,
                OrderNumber = number,
                Price = TicketHolds.CalculateSeatPrice(session.Price, row),
                ContactEmail = email,
                ContactPhone = phone
            });
        }

        if (!string.IsNullOrWhiteSpace(dto.HoldToken))
        {
            var tokenHolds = await _context.SeatHolds.Where(h => h.SessionId == session.Id && h.HoldToken == dto.HoldToken).ToListAsync(ct);
            _context.SeatHolds.RemoveRange(tokenHolds);
        }

        try { await _context.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict("Місце щойно забронював інший користувач. Оберіть інше."); }

        await transaction.CommitAsync(ct);
        return Ok(await BuildAsync(number, ct));
    }

    // GET: api/orders/admin?search=&status=&paymentMethod=&from=&to=&page=1&pageSize=10
    [HttpGet("admin")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> AdminList(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? paymentMethod,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        await TicketHolds.ExpireAsync(_context, ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var lowerBound = from?.Date ?? DateTime.UtcNow.Date.AddDays(-29);
        var upperBound = to?.Date.AddDays(1) ?? DateTime.UtcNow.Date.AddDays(1);
        var query = _context.Tickets.AsNoTracking()
            .Include(t => t.Session).ThenInclude(s => s.Movie)
            .Include(t => t.User)
            .Where(t => t.OrderNumber != null && t.CreatedAt >= lowerBound && t.CreatedAt < upperBound);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t => t.OrderNumber!.Contains(term) || (t.ContactEmail ?? "").Contains(term)
                || (t.ContactPhone ?? "").Contains(term) || t.Session.Movie.Title.Contains(term)
                || (t.User.FirstName + " " + t.User.LastName).Contains(term));
        }

        var tickets = await query.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).ToListAsync(ct);
        var orders = tickets.GroupBy(t => t.OrderNumber!).Select(group =>
        {
            var list = group.OrderBy(t => t.Id).ToList();
            var first = list[0];
            var active = list.Where(t => t.Status != TicketStatus.Cancelled).ToList();
            var shown = active.Count > 0 ? active : list;
            var orderStatus = active.Count == 0 ? "Cancelled"
                : active.All(t => t.Status == TicketStatus.Paid) ? "Paid"
                : active.Any(t => t.PaymentMethod == "onsite") ? "OnSite" : "Pending";
            var subtotal = shown.Sum(t => t.Price);
            var discount = shown.Sum(t => t.Discount);
            var fee = Math.Round((subtotal - discount) * TicketHolds.FeeRate, 0, MidpointRounding.AwayFromZero);
            var customer = $"{first.User.FirstName} {first.User.LastName}".Trim();
            return new
            {
                number = first.OrderNumber,
                customer = string.IsNullOrWhiteSpace(customer) ? "Гість" : customer,
                email = first.ContactEmail,
                phone = first.ContactPhone,
                movieTitle = first.Session.Movie.Title,
                sessionStartTime = first.Session.StartTime,
                hall = first.Session.Hall,
                seatCount = shown.Count,
                total = subtotal - discount + fee,
                status = orderStatus,
                paymentMethod = first.PaymentMethod,
                createdAt = Utc(first.CreatedAt)
            };
        }).ToList();

        if (!string.IsNullOrWhiteSpace(status))
            orders = orders.Where(order => order.status.Equals(status, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(paymentMethod))
            orders = orders.Where(order => string.Equals(order.paymentMethod, paymentMethod, StringComparison.OrdinalIgnoreCase)).ToList();

        var totals = new
        {
            orderCount = orders.Count,
            paidTicketCount = orders.Where(order => order.status == "Paid").Sum(order => order.seatCount),
            revenue = orders.Where(order => order.status == "Paid").Sum(order => order.total),
            cancelledCount = orders.Count(order => order.status == "Cancelled"),
            daily = orders.Where(order => order.status == "Paid")
                .GroupBy(order => order.createdAt.Date).OrderBy(group => group.Key)
                .Select(group => new { date = group.Key, count = group.Count() }).ToList(),
            topMovies = orders.Where(order => order.status == "Paid")
                .GroupBy(order => order.movieTitle).OrderByDescending(group => group.Sum(order => order.seatCount))
                .Take(5).Select(group => new { title = group.Key, tickets = group.Sum(order => order.seatCount) }).ToList()
        };
        var total = orders.Count;
        var items = orders.OrderByDescending(order => order.createdAt).Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Ok(new { items, total, page, pageSize, totals });
    }

    // GET: api/orders/admin/PT-123456
    [HttpGet("admin/{number}")]
    [Authorize(Policy = "Administrators")]
    public async Task<IActionResult> AdminGet(string number, CancellationToken ct)
    {
        await TicketHolds.ExpireAsync(_context, ct);
        var tickets = await _context.Tickets.AsNoTracking()
            .Include(t => t.Session).ThenInclude(s => s.Movie)
            .Include(t => t.User)
            .Where(t => t.OrderNumber == number)
            .OrderBy(t => t.Id)
            .ToListAsync(ct);
        if (tickets.Count == 0) return NotFound();
        var first = tickets[0];
        var customer = $"{first.User.FirstName} {first.User.LastName}".Trim();
        return Ok(new
        {
            customer = new
            {
                name = string.IsNullOrWhiteSpace(customer) ? "Гість" : customer,
                email = first.ContactEmail,
                phone = first.ContactPhone,
                userId = first.UserId
            },
            order = Shape(tickets)
        });
    }

    // GET: api/orders/PT-123456
    [HttpGet("{number}")]
    public async Task<IActionResult> Get(string number, [FromQuery] string? email, CancellationToken ct)
    {
        if (!await CanAccessOrderAsync(number, email, ct)) return OrderAccessDenied();
        await TicketHolds.ExpireAsync(_context, ct);
        var order = await BuildAsync(number, ct);
        return order is null ? NotFound() : Ok(order);
    }

    // GET: api/orders?userId=1
    [HttpGet]
    [Authorize(Policy = "AuthenticatedUsers")]
    public async Task<IActionResult> List([FromQuery] int userId, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
            return Unauthorized();
        if (userId != currentUserId) return Forbid();

        await TicketHolds.ExpireAsync(_context, ct);
        var tickets = await _context.Tickets.AsNoTracking()
            .Include(t => t.Session).ThenInclude(s => s.Movie)
            .Where(t => t.UserId == currentUserId && t.OrderNumber != null)
            .OrderByDescending(t => t.Id)
            .ToListAsync(ct);

        var orders = tickets
            .GroupBy(t => t.OrderNumber!)
            .Select(g => Shape(g.OrderBy(t => t.Id).ToList()))
            .ToList();
        return Ok(orders);
    }

    // POST: api/orders/PT-123456/promo
    [HttpPost("{number}/promo")]
    public async Task<IActionResult> Promo(string number, PromoRequest dto, CancellationToken ct)
    {
        if (!await CanAccessOrderAsync(number, dto.Email, ct)) return OrderAccessDenied();
        await TicketHolds.ExpireAsync(_context, ct);
        if ((dto.Code ?? "").Trim().ToUpperInvariant() != "TINI10")
            return BadRequest("Невірний промокод.");

        var tickets = await _context.Tickets
            .Where(t => t.OrderNumber == number && t.Status == TicketStatus.Pending)
            .ToListAsync(ct);
        if (tickets.Count == 0) return NotFound();

        foreach (var t in tickets) t.Discount = Math.Round(t.Price * 0.10m, 0, MidpointRounding.AwayFromZero);
        await _context.SaveChangesAsync(ct);
        return Ok(await BuildAsync(number, ct));
    }

    // POST: api/orders/PT-123456/pay  (оплата імітується, дані картки на сервер не надходять)
    [HttpPost("{number}/pay")]
    public async Task<IActionResult> Pay(string number, PayRequest dto, CancellationToken ct)
    {
        if (!await CanAccessOrderAsync(number, dto.AccessEmail ?? dto.Email, ct)) return OrderAccessDenied();
        await TicketHolds.ExpireAsync(_context, ct);

        var tickets = await _context.Tickets.Include(t => t.Session).ThenInclude(s => s.Movie)
            .Where(t => t.OrderNumber == number).ToListAsync(ct);
        if (tickets.Count == 0) return NotFound();
        if (tickets.All(t => t.Status == TicketStatus.Cancelled)
            || tickets.Any(t => t.Status == TicketStatus.Pending && TicketHolds.IsExpired(t.CreatedAt, DateTime.UtcNow)))
            return Conflict("Час утримання місць минув. Оберіть місця ще раз.");

        var method = (dto.Method ?? "").Trim().ToLowerInvariant();
        if (method != "card" && method != "wallet" && method != "onsite")
            return BadRequest("Оберіть спосіб оплати.");

        var email = dto.Email?.Trim().ToLowerInvariant();
        var activeTickets = tickets.Where(t => t.Status != TicketStatus.Cancelled).ToList();
        OrderPaymentResult? payment = null;
        if (method != "onsite")
        {
            var subtotal = activeTickets.Sum(t => t.Price - t.Discount);
            var fee = Math.Round(subtotal * TicketHolds.FeeRate, 0, MidpointRounding.AwayFromZero);
            payment = await _paymentGateway.PayAsync(number, method, subtotal + fee, "UAH", email, ct);
            if (!payment.Succeeded)
                return new ContentResult
                {
                    Content = payment.Error ?? "Оплату відхилено. Спробуйте ще раз.",
                    ContentType = "text/plain; charset=utf-8",
                    StatusCode = StatusCodes.Status402PaymentRequired
                };
        }

        var shouldSendTicketEmail = method != "onsite" && tickets.Any(t => t.Status != TicketStatus.Paid);
        foreach (var t in tickets.Where(t => t.Status != TicketStatus.Cancelled))
        {
            t.PaymentMethod = method;
            if (!string.IsNullOrEmpty(email) && email.Contains('@')) t.ContactEmail = email;
            if (method != "onsite")
            {
                t.Status = TicketStatus.Paid;
                t.PaidAt = DateTime.UtcNow;
                t.PaymentReference = payment?.PaymentReference;
            }
        }

        await _context.SaveChangesAsync(ct);
        var paidTickets = tickets.Where(t => t.Status == TicketStatus.Paid).ToList();
        if (shouldSendTicketEmail && paidTickets.Count > 0 && EmailAddressValidator.IsValid(paidTickets[0].ContactEmail))
        {
            var first = paidTickets[0];
            var ticketEmail = EmailTemplates.TicketOrder(number, first.Session.Movie.Title, paidTickets.Select(t => t.SeatNumber), first.Session.StartTime);
            await _emailSender.SendAsync(first.ContactEmail!, ticketEmail.Subject, ticketEmail.Html, ct);
        }
        return Ok(await BuildAsync(number, ct));
    }

    // POST: api/orders/PT-123456/cancel
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(string number, [FromBody] CancelOrderRequest? dto, CancellationToken ct)
    {
        if (!await CanAccessOrderAsync(number, dto?.Email, ct)) return OrderAccessDenied();
        var tickets = await _context.Tickets
            .Include(t => t.Session)
            .Where(t => t.OrderNumber == number)
            .ToListAsync(ct);
        if (tickets.Count == 0) return NotFound();
        if (tickets.All(t => t.Status == TicketStatus.Cancelled)) return Conflict("Замовлення вже скасовано.");

        var sessionStart = Utc(tickets[0].Session.StartTime);
        if (sessionStart - DateTime.UtcNow < TimeSpan.FromHours(2))
            return Conflict("Скасувати замовлення можна не пізніше ніж за 2 години до початку сеансу.");

        var paidCardTickets = tickets.All(t => t.Status == TicketStatus.Paid && t.PaymentMethod == "card")
            ? tickets
            : [];
        RefundRequest? refund = null;
        if (paidCardTickets.Count > 0)
        {
            var subtotal = paidCardTickets.Sum(t => t.Price - t.Discount);
            var fee = Math.Round(subtotal * TicketHolds.FeeRate, 0, MidpointRounding.AwayFromZero);
            refund = new RefundRequest
            {
                OrderNumber = number,
                Amount = subtotal + fee,
                Currency = "UAH",
                CreatedAt = DateTime.UtcNow
            };
        }

        await using (var transaction = await _context.Database.BeginTransactionAsync(ct))
        {
            foreach (var t in tickets) t.Status = TicketStatus.Cancelled;
            if (refund is not null) _context.RefundRequests.Add(refund);
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        if (refund is not null)
        {
            var paymentReferences = paidCardTickets.Select(t => t.PaymentReference).Distinct(StringComparer.Ordinal).ToArray();
            var result = paymentReferences.Length == 1 && !string.IsNullOrWhiteSpace(paymentReferences[0])
                ? await _refundGateway.RefundAsync(number, paymentReferences[0]!, refund.Amount, refund.Currency,
                    tickets[0].ContactEmail, CancellationToken.None)
                : new RefundGatewayResult(false, Error: "The order has no single recorded payment transaction ID.");
            if (result.Succeeded)
            {
                refund.Status = RefundRequestStatus.Succeeded;
                refund.ProviderPaymentId = result.PaymentId;
                refund.CompletedAt = DateTime.UtcNow;
            }
            else
            {
                refund.LastError = result.Error is { Length: > 1000 } error ? error[..1000] : result.Error;
                var now = DateTime.UtcNow;
                var admins = await _context.Users
                    .Where(u => u.Role == UserRole.Admin && (!u.LockoutEnd.HasValue || u.LockoutEnd <= now))
                    .Select(u => u.Email)
                    .ToListAsync(CancellationToken.None);
                var notice = EmailTemplates.RefundPending(number, refund.Amount, result.Error);
                foreach (var admin in admins.Distinct(StringComparer.OrdinalIgnoreCase))
                    await _emailSender.SendAsync(admin, notice.Subject, notice.Html, CancellationToken.None);
            }

            await _context.SaveChangesAsync(CancellationToken.None);
        }
        return NoContent();
    }
}
