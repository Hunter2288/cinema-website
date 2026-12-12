using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;

namespace PokazTiney.UnitTests;

public class SeatAvailabilityTests
{
    [Fact]
    public async Task GetAvailability_FiltersSessionAndOmitsCancelledTickets()
    {
        await using var fixture = await CreateDatabaseAsync();
        fixture.Db.Tickets.AddRange(
            Ticket(1, 1, "1-1", TicketStatus.Paid),
            Ticket(2, 1, "1-2", TicketStatus.Cancelled),
            Ticket(3, 2, "1-3", TicketStatus.Paid));
        await fixture.Db.SaveChangesAsync();

        var result = await Controller(fixture).GetAvailability(1, null, CancellationToken.None);

        var rows = Rows(result);
        Assert.Single(rows);
        Assert.Equal("1-1", rows[0].GetProperty("seatNumber").GetString());
        Assert.False(rows[0].TryGetProperty("userId", out _));
        Assert.False(rows[0].TryGetProperty("orderNumber", out _));
        Assert.False(rows[0].TryGetProperty("ticketId", out _));
    }

    [Fact]
    public async Task GetAvailability_MarksOnlyMatchingLiveHoldAsMine()
    {
        await using var fixture = await CreateDatabaseAsync();
        fixture.Db.SeatHolds.AddRange(
            new SeatHold { SessionId = 1, SeatNumber = "1-1", HoldToken = "mine", ExpiresAt = DateTime.UtcNow.AddMinutes(5) },
            new SeatHold { SessionId = 1, SeatNumber = "1-2", HoldToken = "other", ExpiresAt = DateTime.UtcNow.AddMinutes(5) });
        await fixture.Db.SaveChangesAsync();

        var rows = Rows(await Controller(fixture).GetAvailability(1, "mine", CancellationToken.None));

        Assert.Equal(2, rows.Count);
        Assert.True(rows.Single(row => row.GetProperty("seatNumber").GetString() == "1-1").GetProperty("heldByYou").GetBoolean());
        Assert.False(rows.Single(row => row.GetProperty("seatNumber").GetString() == "1-2").GetProperty("heldByYou").GetBoolean());
    }

    [Fact]
    public async Task GetAvailability_OmitsExpiredSeatHolds()
    {
        await using var fixture = await CreateDatabaseAsync();
        fixture.Db.SeatHolds.Add(new SeatHold
        {
            SessionId = 1,
            SeatNumber = "1-1",
            HoldToken = "expired",
            ExpiresAt = DateTime.UtcNow.AddSeconds(-1)
        });
        await fixture.Db.SaveChangesAsync();

        var rows = Rows(await Controller(fixture).GetAvailability(1, "expired", CancellationToken.None));

        Assert.Empty(rows);
    }

    [Fact]
    public async Task SuccessfulPayment_MakesSeatAppearOccupied()
    {
        await using var fixture = await CreateDatabaseAsync();
        fixture.Db.Tickets.Add(new Ticket
        {
            Id = 1,
            SessionId = 1,
            UserId = 1,
            SeatNumber = "1-1",
            Status = TicketStatus.Pending,
            OrderNumber = "PT-SEAT",
            ContactEmail = "viewer@example.com",
            Price = 100
        });
        await fixture.Db.SaveChangesAsync();
        var orders = new OrdersController(fixture.Db, new TestEmailSender())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        await orders.Pay("PT-SEAT", new PayRequest("card", "viewer@example.com", null), CancellationToken.None);

        var rows = Rows(await Controller(fixture).GetAvailability(1, null, CancellationToken.None));

        Assert.Equal("Paid", rows.Single().GetProperty("status").GetString());
        Assert.Equal("1-1", rows.Single().GetProperty("seatNumber").GetString());
    }

    private static async Task<SqliteAppDbFixture> CreateDatabaseAsync()
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        var movie = new Movie { Id = 1, Title = "Test movie", Genre = "Drama", DurationMinutes = 90 };
        fixture.Db.Movies.Add(movie);
        fixture.Db.Sessions.AddRange(
            new Session { Id = 1, Movie = movie, StartTime = DateTime.UtcNow.AddDays(1), Hall = "A", Location = "Cinema", Price = 100 },
            new Session { Id = 2, Movie = movie, StartTime = DateTime.UtcNow.AddDays(2), Hall = "B", Location = "Cinema", Price = 100 });
        fixture.Db.Users.Add(new User { Id = 1, Email = "viewer@example.com" });
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static Ticket Ticket(int id, int sessionId, string seat, TicketStatus status) => new()
    {
        Id = id,
        SessionId = sessionId,
        UserId = 1,
        SeatNumber = seat,
        Status = status,
        OrderNumber = $"PT-{id}"
    };

    private static List<JsonElement> Rows(IActionResult result)
    {
        var payload = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(result).Value,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        return payload.EnumerateArray().ToList();
    }

    private static TicketsController Controller(SqliteAppDbFixture fixture) => new(fixture.Db);

    private sealed class TestEmailSender : PokazTiney.Api.Services.IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
