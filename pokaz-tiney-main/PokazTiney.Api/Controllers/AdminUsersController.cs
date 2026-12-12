using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;
using PokazTiney.Api.Validation;

namespace PokazTiney.Api.Controllers;

public record InviteUserRequest(string FirstName, string? LastName, string Email, string Role);
public record UpdateManagedUserRequest(string Role, bool Active);

[ApiController]
[Route("api/admin/users")]
[Authorize(Policy = "Administrators")]
public class AdminUsersController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;
    private readonly PasswordHasher<User> _hasher = new();

    public AdminUsersController(AppDbContext context, IEmailSender emailSender, IConfiguration configuration)
    {
        _context = context;
        _emailSender = emailSender;
        _configuration = configuration;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] string? role,
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var now = DateTime.UtcNow;
        var query = _context.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.FirstName.Contains(term) || u.LastName.Contains(term) || u.Email.Contains(term));
        }
        if (Enum.TryParse<UserRole>(role, true, out var parsedRole)) query = query.Where(u => u.Role == parsedRole);
        if (string.Equals(status, "active", StringComparison.OrdinalIgnoreCase))
            query = query.Where(u => !u.LockoutEnd.HasValue || u.LockoutEnd <= now);
        else if (string.Equals(status, "blocked", StringComparison.OrdinalIgnoreCase))
            query = query.Where(u => u.LockoutEnd.HasValue && u.LockoutEnd > now);

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ThenBy(u => u.Email)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new
            {
                u.Id, u.FirstName, u.LastName, u.Email, Role = u.Role.ToString(), u.CreatedAt,
                Active = !u.LockoutEnd.HasValue || u.LockoutEnd <= now
            }).ToListAsync(ct);
        return Ok(new { items, total, page, pageSize });
    }

    [HttpPost]
    public async Task<IActionResult> Invite(InviteUserRequest dto, CancellationToken ct)
    {
        var first = dto.FirstName?.Trim() ?? "";
        var email = dto.Email?.Trim().ToLowerInvariant() ?? "";
        if (first.Length < 2 || !EmailAddressValidator.IsValid(email)) return BadRequest("Перевірте ім’я та email.");
        if (!Enum.TryParse<UserRole>(dto.Role, true, out var role)) return BadRequest("Невідома роль користувача.");
        if (await _context.Users.AnyAsync(u => u.Email == email, ct)) return Conflict("Користувач із таким email уже існує.");

        var user = new User { FirstName = first, LastName = dto.LastName?.Trim() ?? "", Email = email, Role = role };
        user.PasswordHash = _hasher.HashPassword(user, Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        user.PasswordResetTokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        user.PasswordResetExpiresAt = DateTime.UtcNow.AddMinutes(30);
        user.PasswordResetLastSentAt = DateTime.UtcNow;
        _context.Users.Add(user);
        await _context.SaveChangesAsync(ct);

        var baseUrl = _configuration["Email:FrontendBaseUrl"]?.TrimEnd('/') ?? "http://localhost:5500";
        try
        {
            var invitation = EmailTemplates.Invitation($"{baseUrl}/reset-password.html?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}");
            var queued = await _emailSender.SendAsync(email, invitation.Subject, invitation.Html, ct);
            if (!queued)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Обліковий запис створено, але лист не додано до черги. Скористайтеся відновленням пароля, щоб надіслати посилання повторно.");
        }
        catch
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Обліковий запис створено, але лист не надіслано. Скористайтеся відновленням пароля для повторного листа.");
        }
        return CreatedAtAction(nameof(List), new { id = user.Id }, new { user.Id, user.Email, Role = user.Role.ToString(), emailQueued = true });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateManagedUserRequest dto, CancellationToken ct)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();
        if (!Enum.TryParse<UserRole>(dto.Role, true, out var role)) return BadRequest("Невідома роль користувача.");
        if (int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var currentId) && currentId == id)
            return Conflict("Не можна змінити власну роль або вимкнути власний обліковий запис.");

        var now = DateTime.UtcNow;
        var wasActiveAdmin = user.Role == UserRole.Admin && (!user.LockoutEnd.HasValue || user.LockoutEnd <= now);
        var willBeActiveAdmin = role == UserRole.Admin && dto.Active;
        if (wasActiveAdmin && !willBeActiveAdmin)
        {
            var otherActiveAdmins = await _context.Users.CountAsync(u => u.Id != id && u.Role == UserRole.Admin
                && (!u.LockoutEnd.HasValue || u.LockoutEnd <= now), ct);
            if (otherActiveAdmins == 0) return Conflict("У системі має залишатися щонайменше один активний адміністратор.");
        }

        user.Role = role;
        user.LockoutEnd = dto.Active ? null : DateTime.MaxValue;
        if (dto.Active) user.FailedLoginAttempts = 0;
        await _context.SaveChangesAsync(ct);
        return Ok(new { user.Id, user.Email, Role = user.Role.ToString(), Active = dto.Active });
    }
}
