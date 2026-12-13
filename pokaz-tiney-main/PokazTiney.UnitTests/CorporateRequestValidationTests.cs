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
    public async Task Create_ReturnsFieldSpecificValidationErrors()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var request = Request(email: "invalid", guests: 501, phone: "bad") with
        {
            LocationType = "not-a-location",
            EventType = "not-an-event"
        };

        var result = Assert.IsType<BadRequestObjectResult>(await Controller(fixture).Create(request, CancellationToken.None));
        var problem = Assert.IsType<ValidationProblemDetails>(result.Value);
        Assert.Contains(nameof(CreateCorporateRequest.Email), problem.Errors.Keys);
        Assert.Contains(nameof(CreateCorporateRequest.Phone), problem.Errors.Keys);
        Assert.Contains(nameof(CreateCorporateRequest.Guests), problem.Errors.Keys);
        Assert.Contains(nameof(CreateCorporateRequest.LocationType), problem.Errors.Keys);
        Assert.Contains(nameof(CreateCorporateRequest.EventType), problem.Errors.Keys);
    }

    [Fact]
    public async Task Create_AcceptsCocoBirthdayAtRestaurantForThirtyFiveGuests()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Movies.Add(new PokazTiney.Api.Models.Movie { Id = 6, Title = "Коко" });
        await fixture.Db.SaveChangesAsync();
        var desiredDate = DateTime.UtcNow.AddDays(14).Date.AddHours(18).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        var request = new CreateCorporateRequest(6, null, "restaurant", "", 35, "birthday",
            "Тест API", "+380 50 123 45 67", "api-test@example.com", desiredDate, "Форма private.html");

        var result = Assert.IsType<ObjectResult>(await Controller(fixture).Create(request, CancellationToken.None));

        Assert.Equal(StatusCodes.Status201Created, result.StatusCode);
        var saved = Assert.Single(fixture.Db.CorporateRequests);
        Assert.Equal("Ресторан", saved.Location);
        Assert.Equal(35, saved.GuestsCount);
        Assert.Equal("День народження", saved.EventType);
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
        new(null, userId, "cinema", null, guests, "birthday", "Guest Name", phone,
            email, DateTime.Now.AddDays(2).ToString(CultureInfo.InvariantCulture), "Please call first");

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
