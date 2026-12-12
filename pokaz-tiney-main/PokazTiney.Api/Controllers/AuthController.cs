using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;
using PokazTiney.Api.Security;
using PokazTiney.Api.Validation;
using PokazTiney.Api.Services;

namespace PokazTiney.Api.Controllers;

public record RegisterRequest(string Name, string Email, string Password, string? Phone);
public record LoginRequest(string Email, string Password);
public record ForgotPasswordRequest(string Email);
public record ResetPasswordRequest(string Email, string Token, string NewPassword);

public static class UserShape
{
    public static object From(User u) => new
    {
        id = u.Id,
        name = (u.FirstName + " " + u.LastName).Trim(),
        firstName = u.FirstName,
        lastName = u.LastName,
        email = u.Email,
        phone = u.Phone,
        birthDate = u.BirthDate,
        avatarUrl = u.AvatarUrl,
        role = u.Role.ToString()
    };
}

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly AccessTokenService _tokens;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;
    private readonly PasswordHasher<User> _hasher = new();

    public AuthController(AppDbContext context, AccessTokenService tokens, IEmailSender emailSender, IConfiguration configuration)
    {
        _context = context;
        _tokens = tokens;
        _emailSender = emailSender;
        _configuration = configuration;
    }

    // POST: api/auth/register
    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(RegisterRequest dto, CancellationToken cancellationToken)
    {
        var name = dto.Name?.Trim() ?? "";
        var email = dto.Email?.Trim().ToLowerInvariant() ?? "";
        var password = dto.Password ?? "";
        var phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();

        if (name.Length < 2)
            return BadRequest("Введіть ім'я (мінімум 2 символи).");
        if (!EmailAddressValidator.IsValid(email))
            return BadRequest("Введіть коректний email.");
        if (password.Length < 8)
            return BadRequest("Пароль має містити щонайменше 8 символів.");

        var parts = name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var first = parts[0];
        var last = parts.Length > 1 ? parts[1] : "";

        var existing = await _context.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        // Guest accounts may own orders, so registration cannot claim an email without verification.
        if (existing is not null)
            return Conflict(existing.PasswordHash == ""
                ? "Цей e-mail уже використовується для гостьового замовлення."
                : "Цей e-mail уже зареєстровано.");

        var user = new User
        {
            FirstName = first,
            LastName = last,
            Email = email,
            Phone = phone,
            Role = UserRole.Viewer
        };
        user.PasswordHash = _hasher.HashPassword(user, password);

        _context.Users.Add(user);
        await _context.SaveChangesAsync(cancellationToken);

        return StatusCode(201, new { user = UserShape.From(user), accessToken = _tokens.Create(user) });
    }

    // POST: api/auth/login
    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginRequest dto, CancellationToken cancellationToken)
    {
        const int maxFailedAttempts = 5;
        const int lockoutMinutes = 15;
        const string invalidCredentials = "\u041d\u0435\u0432\u0456\u0440\u043d\u0438\u0439 e-mail \u0430\u0431\u043e \u043f\u0430\u0440\u043e\u043b\u044c.";

        var email = dto.Email?.Trim().ToLowerInvariant() ?? "";
        var password = dto.Password ?? "";
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
        if (user is null)
            return Unauthorized(invalidCredentials);

        var now = DateTime.UtcNow;
        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > now)
            return Unauthorized(invalidCredentials);

        if (user.LockoutEnd.HasValue)
        {
            user.LockoutEnd = null;
            user.FailedLoginAttempts = 0;
        }

        PasswordVerificationResult result;
        try
        {
            result = _hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        }
        catch (FormatException)
        {
            result = PasswordVerificationResult.Failed;
        }

        if (result == PasswordVerificationResult.Failed)
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= maxFailedAttempts)
                user.LockoutEnd = now.AddMinutes(lockoutMinutes);

            await _context.SaveChangesAsync(cancellationToken);
            return Unauthorized(invalidCredentials);
        }

        if (user.FailedLoginAttempts > 0)
        {
            user.FailedLoginAttempts = 0;
            user.LockoutEnd = null;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return Ok(new { user = UserShape.From(user), accessToken = _tokens.Create(user) });
    }

    [HttpPost("forgot-password")]
    [EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest dto, CancellationToken ct)
    {
        const string response = "Якщо обліковий запис із таким email існує, на нього надіслано інструкцію.";
        var email = dto.Email?.Trim().ToLowerInvariant() ?? "";
        if (!EmailAddressValidator.IsValid(email)) return Ok(response);

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email && u.PasswordHash != "", ct);
        if (user is null) return Ok(response);

        var now = DateTime.UtcNow;
        if (user.PasswordResetLastSentAt.HasValue
            && now - user.PasswordResetLastSentAt.Value < TimeSpan.FromSeconds(45))
            return Ok(response);

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        user.PasswordResetTokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        user.PasswordResetExpiresAt = now.AddMinutes(30);
        user.PasswordResetLastSentAt = now;
        await _context.SaveChangesAsync(ct);

        var baseUrl = _configuration["Email:FrontendBaseUrl"]?.TrimEnd('/') ?? "http://localhost:5500";
        var resetUrl = $"{baseUrl}/reset-password.html?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
        var resetEmail = EmailTemplates.PasswordReset(resetUrl);
        await _emailSender.SendAsync(email, resetEmail.Subject, resetEmail.Html, ct);
        return Ok(response);
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest dto, CancellationToken ct)
    {
        var email = dto.Email?.Trim().ToLowerInvariant() ?? "";
        var token = dto.Token?.Trim() ?? "";
        var password = dto.NewPassword ?? "";
        if (!EmailAddressValidator.IsValid(email) || password.Length < 8 || token.Length == 0)
            return BadRequest("Посилання недійсне або термін його дії завершився.");

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        var suppliedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        if (user?.PasswordResetTokenHash is null || !user.PasswordResetExpiresAt.HasValue
            || user.PasswordResetExpiresAt.Value <= DateTime.UtcNow
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(user.PasswordResetTokenHash), Encoding.ASCII.GetBytes(suppliedHash)))
            return BadRequest("Посилання недійсне або термін його дії завершився.");

        user.PasswordHash = _hasher.HashPassword(user, password);
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        user.PasswordResetTokenHash = null;
        user.PasswordResetExpiresAt = null;
        user.PasswordResetLastSentAt = null;
        await _context.SaveChangesAsync(ct);
        return Ok("Пароль змінено. Тепер увійдіть з новим паролем.");
    }
}
