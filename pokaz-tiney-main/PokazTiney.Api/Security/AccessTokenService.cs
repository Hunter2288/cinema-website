using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Security;

public sealed class AccessTokenService
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(8);
    private readonly IDataProtector _protector;

    public AccessTokenService(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("PokazTiney.Api.AccessTokens.v1");
    }

    public string Create(User user)
    {
        var payload = new AccessTokenPayload(
            user.Id,
            user.Email,
            user.Role.ToString(),
            DateTimeOffset.UtcNow.Add(TokenLifetime).ToUnixTimeSeconds());
        return _protector.Protect(JsonSerializer.Serialize(payload));
    }

    public ClaimsPrincipal? Validate(string token)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<AccessTokenPayload>(_protector.Unprotect(token));
            if (payload is null || payload.ExpiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds()) return null;

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, payload.UserId.ToString()),
                new Claim(ClaimTypes.Name, payload.Email),
                new Claim(ClaimTypes.Role, payload.Role)
            };
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            return null;
        }
    }

    public sealed record AccessTokenPayload(int UserId, string Email, string Role, long ExpiresAt);
}
