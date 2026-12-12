using System.Collections;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class EquipmentKitAvailabilityTests
{
    [Fact]
    public async Task Availability_ReportsAllKitsTakenWhenAllAreReserved()
    {
        var desiredDate = DateTime.Today.AddDays(8).AddHours(12);
        await using var fixture = await CreateDatabaseAsync(
            Request(1, desiredDate, 1), Request(2, desiredDate, 2), Request(3, desiredDate, 3), Request(4, desiredDate, null));
        var result = await Controller(fixture).EquipmentAvailability(4, CancellationToken.None);

        var availability = ReadAvailability(result);
        Assert.Equal(3, availability.Count);
        Assert.All(availability, kit => Assert.False(kit.Available));
    }

    [Fact]
    public async Task Availability_ReportsLastUnreservedKitAsAvailable()
    {
        var desiredDate = DateTime.Today.AddDays(8).AddHours(12);
        await using var fixture = await CreateDatabaseAsync(
            Request(1, desiredDate, 1), Request(2, desiredDate, 2), Request(3, desiredDate, null));
        var result = await Controller(fixture).EquipmentAvailability(3, CancellationToken.None);

        var availability = ReadAvailability(result);
        Assert.False(availability.Single(kit => kit.Number == 1).Available);
        Assert.False(availability.Single(kit => kit.Number == 2).Available);
        Assert.True(availability.Single(kit => kit.Number == 3).Available);
    }

    [Fact]
    public async Task Availability_KeepsCurrentAssignmentAvailableToItsRequest()
    {
        var desiredDate = DateTime.Today.AddDays(8).AddHours(12);
        await using var fixture = await CreateDatabaseAsync(Request(1, desiredDate, 2), Request(2, desiredDate, null));
        var result = await Controller(fixture).EquipmentAvailability(1, CancellationToken.None);

        var selected = ReadAvailability(result).Single(kit => kit.Number == 2);
        Assert.True(selected.Available);
        Assert.True(selected.AssignedToThisRequest);
    }

    private static async Task<SqliteAppDbFixture> CreateDatabaseAsync(params CorporateRequest[] requests)
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.CorporateRequests.AddRange(requests);
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static AdminRequestsController Controller(SqliteAppDbFixture fixture) =>
        new(fixture.Db, new TestEmailSender());

    private static List<KitAvailability> ReadAvailability(Microsoft.AspNetCore.Mvc.IActionResult result)
    {
        var response = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(result);
        var rows = Assert.IsAssignableFrom<IEnumerable>(response.Value).Cast<object>();
        return rows.Select(row => new KitAvailability(
            (int)row.GetType().GetProperty("kitNumber")!.GetValue(row)!,
            (bool)row.GetType().GetProperty("available")!.GetValue(row)!,
            (bool)row.GetType().GetProperty("assignedToThisRequest")!.GetValue(row)!)).ToList();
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

    private sealed record KitAvailability(int Number, bool Available, bool AssignedToThisRequest);

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
