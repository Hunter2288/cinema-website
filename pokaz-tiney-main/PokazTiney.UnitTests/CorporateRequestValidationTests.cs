using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Services;
using PokazTiney.Api.Validation;

namespace PokazTiney.UnitTests;

public class CorporateRequestValidationTests
{
    [Theory]
    [InlineData(2026, 12, 13, 11, 30, 2026, 12, 13, 10, 0, false)]
    [InlineData(2026, 12, 13, 12, 30, 2026, 12, 13, 10, 0, true)]
    [InlineData(2026, 7, 13, 11, 30, 2026, 7, 13, 9, 0, false)]
    [InlineData(2026, 7, 13, 12, 30, 2026, 7, 13, 9, 0, true)]
    public void IsInFuture_UsesKyivWallTimeAcrossSeasonalOffsets(
        int desiredYear, int desiredMonth, int desiredDay, int desiredHour, int desiredMinute,
        int nowYear, int nowMonth, int nowDay, int nowHour, int nowMinute, bool expected)
    {
        var desired = new DateTime(desiredYear, desiredMonth, desiredDay, desiredHour, desiredMinute, 0, DateTimeKind.Unspecified);
        var utcNow = new DateTime(nowYear, nowMonth, nowDay, nowHour, nowMinute, 0, DateTimeKind.Utc);

        Assert.Equal(expected, CorporateRequestDateValidator.IsInFuture(desired, utcNow));
    }

    [Fact]
    public async Task Create_RejectsInvalidGuestEmail()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var result = await Controller(fixture).Create(Request(email: "invalid-email"), CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234567890")]
    [InlineData("+380501234567")]
    [InlineData("+380 5 123 45 67")]
    [InlineData("+380 50 abc 45 67")]
    public async Task Create_RejectsInvalidGuestPhone(string phone)
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();

        var result = await Controller(fixture).Create(Request(phone: phone), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(fixture.Db.CorporateRequests);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(501)]
    public async Task Create_RejectsGuestCountOutsideAllowedRange(int guests)
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var result = await Controller(fixture).Create(Request(guests: guests), CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Create_PreventsAnonymousGuestFromClaimingAnAccount()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var result = await Controller(fixture).Create(Request(userId: 42), CancellationToken.None);
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Create_StoresValidGuestRequestWithNewStatusAndOneTimeStatusToken()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var result = await Controller(fixture).Create(Request(), CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, response.StatusCode);
        var payload = JsonSerializer.SerializeToElement(response.Value);
        Assert.Equal(1, payload.GetProperty("id").GetInt32());
        Assert.Equal("ЗП-0001", payload.GetProperty("number").GetString());
        Assert.Equal("New", payload.GetProperty("status").GetString());
        Assert.False(string.IsNullOrWhiteSpace(payload.GetProperty("statusToken").GetString()));
        var saved = Assert.Single(fixture.Db.CorporateRequests);
        Assert.Null(saved.UserId);
        Assert.Equal(1, saved.Id);
        Assert.Equal("New", saved.Status.ToString());
        Assert.NotEqual(payload.GetProperty("statusToken").GetString(), saved.StatusTokenHash);
    }

    private static CorporateRequestsController Controller(SqliteAppDbFixture fixture) =>
        new(fixture.Db, new TestEmailSender(), new ConfigurationBuilder().Build(), NullLogger<CorporateRequestsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

    private static CreateCorporateRequest Request(string email = "guest@example.com", int guests = 20, int? userId = null,
        string phone = "+380 00 000 00 00") =>
        new(null, userId, "cinema", null, guests, "private screening", "Guest Name", phone,
            email, DateTime.Now.AddDays(2).ToString(CultureInfo.InvariantCulture), "Please call first");

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
