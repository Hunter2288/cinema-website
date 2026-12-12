using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Security;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class PasswordResetTests
{
    [Fact]
    public async Task ResetPassword_ChangesPasswordAndConsumesValidToken()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        const string token = "valid-reset-token";
        fixture.Db.Users.Add(new User
        {
            Id = 1,
            Email = "viewer@example.com",
            PasswordHash = "old-hash",
            PasswordResetTokenHash = Hash(token),
            PasswordResetExpiresAt = DateTime.UtcNow.AddMinutes(5),
            PasswordResetLastSentAt = DateTime.UtcNow
        });
        await fixture.Db.SaveChangesAsync();

        var result = await Controller(fixture).ResetPassword(
            new ResetPasswordRequest("VIEWER@example.com", token, "newPassword123"), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        var user = fixture.Db.Users.Single();
        Assert.Null(user.PasswordResetTokenHash);
        Assert.Null(user.PasswordResetExpiresAt);
        Assert.Null(user.PasswordResetLastSentAt);
        Assert.NotEqual("old-hash", user.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success,
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, "newPassword123"));
    }

    [Theory]
    [InlineData("wrong-token", 5)]
    [InlineData("valid-reset-token", -1)]
    public async Task ResetPassword_RejectsInvalidOrExpiredToken(string token, int minutesRemaining)
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.Add(new User
        {
            Id = 1,
            Email = "viewer@example.com",
            PasswordHash = "old-hash",
            PasswordResetTokenHash = Hash("valid-reset-token"),
            PasswordResetExpiresAt = DateTime.UtcNow.AddMinutes(minutesRemaining)
        });
        await fixture.Db.SaveChangesAsync();

        var result = await Controller(fixture).ResetPassword(
            new ResetPasswordRequest("viewer@example.com", token, "newPassword123"), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("old-hash", fixture.Db.Users.Single().PasswordHash);
    }

    [Fact]
    public async Task ResetPassword_RejectsWeakNewPassword()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();

        var result = await Controller(fixture).ResetPassword(
            new ResetPasswordRequest("viewer@example.com", "token", "short"), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    private static AuthController Controller(SqliteAppDbFixture fixture) => new(
        fixture.Db,
        new AccessTokenService(new EphemeralDataProtectionProvider()),
        new TestEmailSender(),
        new ConfigurationBuilder().Build());

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
