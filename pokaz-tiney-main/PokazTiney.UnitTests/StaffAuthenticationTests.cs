using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Security;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class StaffAuthenticationTests
{
    [Theory]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Admin)]
    public async Task Login_AllowsStaffWithValidCredentials(UserRole role)
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        AddStaffUser(fixture, role);

        var result = await Controller(fixture).Login(
            new LoginRequest("staff@example.com", "correct-password"), CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(result);
        var payload = JsonSerializer.SerializeToElement(response.Value);
        Assert.Equal(role.ToString(), payload.GetProperty("user").GetProperty("role").GetString());
        Assert.False(string.IsNullOrWhiteSpace(payload.GetProperty("accessToken").GetString()));
    }

    [Fact]
    public async Task Login_UsesSameGenericMessageForWrongPasswordAndUnknownEmail()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        AddStaffUser(fixture, UserRole.Manager);
        var controller = Controller(fixture);

        var wrongPassword = Assert.IsType<UnauthorizedObjectResult>(await controller.Login(
            new LoginRequest("staff@example.com", "wrong-password"), CancellationToken.None));
        var unknownEmail = Assert.IsType<UnauthorizedObjectResult>(await controller.Login(
            new LoginRequest("unknown@example.com", "wrong-password"), CancellationToken.None));

        Assert.Equal(wrongPassword.Value, unknownEmail.Value);
        Assert.Equal("\u041d\u0435\u0432\u0456\u0440\u043d\u0438\u0439 e-mail \u0430\u0431\u043e \u043f\u0430\u0440\u043e\u043b\u044c.", wrongPassword.Value);
    }

    [Fact]
    public async Task Login_LocksOutCorrectPasswordAfterFiveFailedAttempts()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var user = AddStaffUser(fixture, UserRole.Manager);
        var controller = Controller(fixture);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var result = await controller.Login(
                new LoginRequest(user.Email, "wrong-password"), CancellationToken.None);
            Assert.IsType<UnauthorizedObjectResult>(result);
        }

        var sixthAttempt = await controller.Login(
            new LoginRequest(user.Email, "correct-password"), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(sixthAttempt);
        Assert.Equal(5, user.FailedLoginAttempts);
        Assert.True(user.LockoutEnd > DateTime.UtcNow);
    }

    private static User AddStaffUser(SqliteAppDbFixture fixture, UserRole role)
    {
        var user = new User
        {
            Id = 1,
            FirstName = "Staff",
            Email = "staff@example.com",
            Role = role
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, "correct-password");
        fixture.Db.Users.Add(user);
        fixture.Db.SaveChanges();
        return user;
    }

    private static AuthController Controller(SqliteAppDbFixture fixture) => new(
        fixture.Db,
        new AccessTokenService(new EphemeralDataProtectionProvider()),
        new TestEmailSender(),
        new ConfigurationBuilder().Build());

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) =>
            Task.FromResult(true);
    }
}
