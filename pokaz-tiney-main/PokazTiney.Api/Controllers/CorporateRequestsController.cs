using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;
using PokazTiney.Api.Validation;

namespace PokazTiney.Api.Controllers;

public record CreateCorporateRequest(
    int? MovieId, int? UserId, string LocationType, string? Address, int Guests, string EventType,
    string Name, string Phone, string Email, string DesiredDate, string? Comment);

[ApiController]
[Route("api/[controller]")]
public class CorporateRequestsController : ControllerBase
{
    private static readonly IReadOnlyDictionary<string, string> EventTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["birthday"] = "День народження",
        ["corporate"] = "Корпоратив",
        ["romantic-evening"] = "Романтичний вечір",
        ["friends-party"] = "Вечірка з друзями",
        ["other"] = "Інше",
        ["День народження"] = "День народження",
        ["Корпоратив"] = "Корпоратив",
        ["Романтичний вечір"] = "Романтичний вечір",
        ["Вечірка з друзями"] = "Вечірка з друзями",
        ["Інше"] = "Інше"
    };

    private readonly AppDbContext _context;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CorporateRequestsController> _logger;

    public CorporateRequestsController(AppDbContext context, IEmailSender emailSender,
        IConfiguration configuration, ILogger<CorporateRequestsController> logger)
    {
        _context = context;
        _emailSender = emailSender;
        _configuration = configuration;
        _logger = logger;
    }

    private static decimal Estimate(string type, int guests)
    {
        var basePrice = type == "cinema" ? 4500m : type == "restaurant" ? 6000m : 7500m;
        return basePrice + Math.Max(0, guests - 20) * 50m;
    }

    private static object Shape(CorporateRequest r, string? movieTitle, string? statusToken = null) => new
    {
        id = r.Id,
        number = $"ЗП-{r.Id:D4}",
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
        movieId = r.MovieId,
        movieTitle,
        estimatedPrice = r.EstimatedPrice,
        createdAt = DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc),
        statusToken
    };

    private static string HashStatusToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string CreateStatusToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    private static bool HasValidStatusToken(string? token, string? tokenHash)
    {
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(tokenHash)) return false;
        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(HashStatusToken(token)), Convert.FromHexString(tokenHash));
        }
        catch (FormatException) { return false; }
    }

    // POST: api/requests (canonical) and api/corporaterequests (legacy frontend route)
    [HttpPost]
    [HttpPost("~/api/requests")]
    public async Task<IActionResult> Create(CreateCorporateRequest dto, CancellationToken ct)
    {
        var name = dto.Name?.Trim() ?? "";
        var phone = dto.Phone?.Trim() ?? "";
        var email = dto.Email?.Trim().ToLowerInvariant() ?? "";
        var type = (dto.LocationType ?? "").Trim().ToLowerInvariant();
        var eventType = (dto.EventType ?? "").Trim();

        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        void AddError(string field, string message) => errors[field] = [message];

        if (name.Length < 2) AddError(nameof(dto.Name), "Введіть ім'я (щонайменше 2 символи).");
        if (!PhoneNumberValidator.IsValidUkrainianNumber(phone)) AddError(nameof(dto.Phone), "Введіть телефон у форматі +380 XX XXX XX XX.");
        if (!EmailAddressValidator.IsValid(email)) AddError(nameof(dto.Email), "Введіть коректний email.");
        if (dto.Guests < 1 || dto.Guests > 500) AddError(nameof(dto.Guests), "Кількість гостей має бути числом від 1 до 500.");
        if (type != "cinema" && type != "restaurant" && type != "custom") AddError(nameof(dto.LocationType), "Оберіть кінозал, ресторан або власну локацію.");
        if (type == "custom" && string.IsNullOrWhiteSpace(dto.Address)) AddError(nameof(dto.Address), "Вкажіть адресу проведення.");
        if (!EventTypes.ContainsKey(eventType)) AddError(nameof(dto.EventType), "Оберіть тип заходу зі списку.");

        var dateParsed = DateTime.TryParse(dto.DesiredDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var when);
        if (!dateParsed || !CorporateRequestDateValidator.IsInFuture(when, DateTime.UtcNow))
            AddError(nameof(dto.DesiredDate), "Оберіть дату й час у майбутньому у форматі YYYY-MM-DDTHH:mm:ss.");
        if (errors.Count > 0) return BadRequest(new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Перевірте поля заявки."
        });

        string? movieTitle = null;
        if (dto.MovieId.HasValue)
        {
            movieTitle = await _context.Movies.Where(m => m.Id == dto.MovieId.Value).Select(m => m.Title).FirstOrDefaultAsync(ct);
            if (movieTitle is null) return BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]> { [nameof(dto.MovieId)] = ["Обраний фільм не знайдено."] })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Перевірте поля заявки."
            });
        }

        var label = type == "cinema" ? "Кінозал" : type == "restaurant" ? "Ресторан" : dto.Address!.Trim();

        int? ownerUserId = null;
        string? statusToken = null;
        if (User.Identity?.IsAuthenticated == true)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Unauthorized();
            if (dto.UserId.HasValue && dto.UserId.Value != currentUserId) return Forbid();
            ownerUserId = currentUserId;
        }
        else
        {
            if (dto.UserId.HasValue) return Unauthorized();
            statusToken = CreateStatusToken();
        }

        var request = new CorporateRequest
        {
            ContactName = name,
            ContactPhone = phone,
            ContactEmail = email,
            Location = label,
            LocationType = type,
            EventType = EventTypes[eventType],
            MovieId = dto.MovieId,
            UserId = ownerUserId,
            StatusTokenHash = statusToken is null ? null : HashStatusToken(statusToken),
            DesiredDate = when,
            GuestsCount = dto.Guests,
            Comment = string.IsNullOrWhiteSpace(dto.Comment) ? null : dto.Comment.Trim(),
            EstimatedPrice = Estimate(type, dto.Guests)
        };

        _context.CorporateRequests.Add(request);
        await _context.SaveChangesAsync(ct);

        try
        {
            var managerEmails = await _context.Users.AsNoTracking()
                .Where(user => user.Role == UserRole.Manager || user.Role == UserRole.Admin)
                .Select(user => user.Email)
                .Distinct()
                .ToListAsync(ct);
            if (managerEmails.Count == 0 && !string.IsNullOrWhiteSpace(_configuration["Email:ManagerAddress"]))
                managerEmails.Add(_configuration["Email:ManagerAddress"]!.Trim());

            if (managerEmails.Count == 0)
                _logger.LogWarning("No manager recipient is available for request {RequestId} notification.", request.Id);
            else
            {
                var notification = EmailTemplates.NewCorporateRequest(request.Id, request.DesiredDate,
                    request.GuestsCount, request.Location, movieTitle);
                foreach (var recipient in managerEmails)
                {
                    if (!await _emailSender.SendAsync(recipient, notification.Subject, notification.Html, ct))
                        _logger.LogWarning("Could not queue the new request notification for {Recipient}.", recipient);
                }
            }
        }
        catch (Exception exception)
        {
            _logger.LogError("Request {RequestId} was saved, but manager notification failed with {ErrorType}.",
                request.Id, exception.GetType().Name);
        }

        return StatusCode(201, Shape(request, movieTitle, statusToken));
    }

    // GET: api/corporaterequests/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, [FromQuery] string? statusToken, CancellationToken ct)
    {
        var r = await _context.CorporateRequests.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (r is null) return NotFound();

        var hasAccess = User.IsInRole("Admin") || User.IsInRole("Manager")
            || (r.UserId.HasValue && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId)
                && r.UserId.Value == currentUserId)
            || (!r.UserId.HasValue && HasValidStatusToken(statusToken, r.StatusTokenHash));
        if (!hasAccess) return NotFound();

        var title = r.MovieId.HasValue
            ? await _context.Movies.Where(m => m.Id == r.MovieId.Value).Select(m => m.Title).FirstOrDefaultAsync(ct)
            : null;
        return Ok(Shape(r, title));
    }

    // GET: api/corporaterequests?userId=1
    [HttpGet]
    [Authorize(Policy = "AuthenticatedUsers")]
    public async Task<IActionResult> List([FromQuery] int? userId, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
            return Unauthorized();
        if (userId.HasValue && userId.Value != currentUserId) return Forbid();

        var list = await _context.CorporateRequests.AsNoTracking()
            .Where(r => r.UserId == currentUserId).OrderByDescending(r => r.Id).ToListAsync(ct);
        var ids = list.Where(r => r.MovieId.HasValue).Select(r => r.MovieId!.Value).Distinct().ToList();
        var titles = await _context.Movies.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Title, ct);
        return Ok(list.Select(r => Shape(r, r.MovieId.HasValue && titles.TryGetValue(r.MovieId.Value, out var t) ? t : null)));
    }
}
