using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class RequestDecisionTests
{
    [Fact]
    public async Task Confirm_SavesStatusAndHistoryWhenKitIsAssigned()
    {
        await using var fixture = await CreateDatabaseAsync(Request(1, kit: 1));

        var result = await Controller(fixture).Confirm(1, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(RequestStatus.Confirmed, fixture.Db.CorporateRequests.Single().Status);
        var history = Assert.Single(fixture.Db.RequestStatusHistory);
        Assert.Equal(RequestStatus.Confirmed, history.Status);
        Assert.Equal(RequestStatus.New, history.PreviousStatus);
    }

    [Fact]
    public async Task Confirm_RequiresEquipmentAssignment()
    {
        await using var fixture = await CreateDatabaseAsync(Request(1, kit: null));

        var result = await Controller(fixture).Confirm(1, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(RequestStatus.New, fixture.Db.CorporateRequests.Single().Status);
    }

    [Fact]
    public async Task Reject_RequiresReason()
    {
        await using var fixture = await CreateDatabaseAsync(Request(1, kit: null));

        var result = await Controller(fixture).Reject(1, new RequestDecision("  "), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(RequestStatus.New, fixture.Db.CorporateRequests.Single().Status);
    }

    [Fact]
    public async Task Reject_StoresTrimmedReasonInHistory()
    {
        await using var fixture = await CreateDatabaseAsync(Request(1, kit: null));

        var result = await Controller(fixture).Reject(1, new RequestDecision("  Not available  "), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(RequestStatus.Rejected, fixture.Db.CorporateRequests.Single().Status);
        Assert.Equal("Not available", Assert.Single(fixture.Db.RequestStatusHistory).Reason);
    }

    [Fact]
    public async Task ProposeTime_StoresHistoryAndEmailsCustomer()
    {
        await using var fixture = await CreateDatabaseAsync(Request(1, kit: null));
        var sender = new TestEmailSender();
        var controller = Controller(fixture, sender);

        var result = await controller.ProposeTime(1, new RequestTimeProposal("2099-06-14T18:30"), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        var history = Assert.Single(fixture.Db.RequestStatusHistory);
        Assert.Equal(RequestStatus.New, history.PreviousStatus);
        Assert.Equal(RequestStatus.New, history.Status);
        Assert.Contains("14.06.2099 18:30", history.Reason);
        Assert.Equal(7, history.ChangedByUserId);
        Assert.Equal("guest1@example.com", sender.Recipient);
        Assert.Contains("14.06.2099 18:30", sender.HtmlBody);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("2000-01-01T12:00")]
    [InlineData("not-a-date")]
    public async Task ProposeTime_RejectsInvalidOrPastDate(string? desiredDate)
    {
        await using var fixture = await CreateDatabaseAsync(Request(1, kit: null));

        var result = await Controller(fixture).ProposeTime(1, new RequestTimeProposal(desiredDate), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(fixture.Db.RequestStatusHistory);
    }

    private static async Task<SqliteAppDbFixture> CreateDatabaseAsync(CorporateRequest request)
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.CorporateRequests.Add(request);
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static AdminRequestsController Controller(SqliteAppDbFixture fixture, TestEmailSender? sender = null) => new(fixture.Db, sender ?? new TestEmailSender())
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "7")], "test"))
            }
        }
    };

    private static CorporateRequest Request(int id, int? kit) => new()
    {
        Id = id,
        ContactName = $"Guest {id}",
        ContactEmail = $"guest{id}@example.com",
        ContactPhone = "0000000000",
        Location = "Main hall",
        LocationType = "cinema",
        EventType = "private screening",
        DesiredDate = DateTime.Today.AddDays(10),
        GuestsCount = 20,
        EquipmentKitNumber = kit
    };

    private sealed class TestEmailSender : IEmailSender
    {
        public string? Recipient { get; private set; }
        public string? HtmlBody { get; private set; }
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct)
        {
            Recipient = recipient;
            HtmlBody = htmlBody;
            return Task.FromResult(true);
        }
    }
}
