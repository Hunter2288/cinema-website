using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class CorporateRequestFormTests
{
    [Fact]
    public void Create_ExposesCanonicalRequestsApiRoute()
    {
        var routes = typeof(CorporateRequestsController).GetMethod(nameof(CorporateRequestsController.Create))!
            .GetCustomAttributes<Microsoft.AspNetCore.Mvc.HttpPostAttribute>()
            .Select(attribute => attribute.Template);

        Assert.Contains("~/api/requests", routes);
    }

    [Fact]
    public async Task Create_RequiresAddressForCustomLocation()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();

        var result = await Controller(fixture).Create(Request(locationType: "custom"), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Theory]
    [InlineData("invalid-date")]
    [InlineData("2020-01-01T00:00:00")]
    public async Task Create_RequiresFutureDate(string desiredDate)
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();

        var result = await Controller(fixture).Create(Request(desiredDate: desiredDate), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Create_TrimsAndNormalizesAcceptedFormFields()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();

        var result = await Controller(fixture).Create(Request(
            email: "  GUEST@EXAMPLE.COM ", locationType: "custom", address: "  Outside venue  ", comment: "  Call first  "),
            CancellationToken.None);

        Assert.Equal(StatusCodes.Status201Created, Assert.IsType<ObjectResult>(result).StatusCode);
        var saved = Assert.Single(fixture.Db.CorporateRequests);
        Assert.Equal("guest@example.com", saved.ContactEmail);
        Assert.Equal("Outside venue", saved.Location);
        Assert.Equal("Call first", saved.Comment);
    }

    private static CorporateRequestsController Controller(SqliteAppDbFixture fixture) =>
        new(fixture.Db, new TestEmailSender(), new ConfigurationBuilder().Build(), NullLogger<CorporateRequestsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

    private static CreateCorporateRequest Request(string email = "guest@example.com", string locationType = "cinema",
        string? address = null, string? comment = null, string? desiredDate = null) =>
        new(null, null, locationType, address, 20, "private screening", "Guest Name", "+380 00 000 00 00",
            email, desiredDate ?? DateTime.Now.AddDays(2).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture), comment);

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
