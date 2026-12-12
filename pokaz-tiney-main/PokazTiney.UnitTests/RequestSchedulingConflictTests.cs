using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class RequestSchedulingConflictTests
{
    [Fact]
    public async Task AssignEquipment_RejectsKitAlreadyReservedForSameTime()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var desiredDate = DateTime.Today.AddDays(10).AddHours(12);
        fixture.Db.CorporateRequests.AddRange(
            Request(1, desiredDate, kit: 2),
            Request(2, desiredDate, kit: null));
        await fixture.Db.SaveChangesAsync();
        var controller = CreateController(fixture.Db);

        var result = await controller.AssignEquipment(2, new EquipmentAssignmentRequest(2), CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task Confirm_RejectsLocationAlreadyConfirmedAtSameDateAndTime()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var desiredDate = DateTime.Today.AddDays(10).AddHours(12);
        var existing = Request(1, desiredDate, kit: 1);
        existing.Status = RequestStatus.Confirmed;
        fixture.Db.CorporateRequests.AddRange(existing, Request(2, desiredDate, kit: 2));
        await fixture.Db.SaveChangesAsync();
        var controller = CreateController(fixture.Db);

        var result = await controller.Confirm(2, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task Confirm_AllowsSameLocationAtDifferentTime()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var desiredDate = DateTime.Today.AddDays(10).AddHours(12);
        var existing = Request(1, desiredDate, kit: 1);
        existing.Status = RequestStatus.Confirmed;
        fixture.Db.CorporateRequests.AddRange(existing, Request(2, desiredDate.AddMinutes(1), kit: 2));
        await fixture.Db.SaveChangesAsync();
        var controller = CreateController(fixture.Db);

        var result = await controller.Confirm(2, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    private static CorporateRequest Request(int id, DateTime desiredDate, int? kit) => new()
    {
        Id = id,
        ContactName = $"Guest {id}",
        ContactEmail = $"guest{id}@example.com",
        ContactPhone = "0000000000",
        Location = "Main hall",
        LocationType = "cinema",
        EventType = "private screening",
        DesiredDate = desiredDate,
        GuestsCount = 20,
        EquipmentKitNumber = kit
    };

    private static AdminRequestsController CreateController(PokazTiney.Api.Data.AppDbContext db) => new(db, new TestEmailSender())
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) }
        }
    };

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
