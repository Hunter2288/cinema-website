using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;

namespace PokazTiney.UnitTests;

public class TicketHoldExpirationIntegrationTests
{
    [Fact]
    public async Task ExpireAsync_CancelsPendingTicketAtTenMinuteBoundaryAndWritesHistory()
    {
        await using var fixture = await CreateDatabaseAsync();
        var now = DateTime.UtcNow;
        await AddTicketAsync(fixture, TicketStatus.Pending, now.AddMinutes(-10), "1-1");

        var expired = await TicketHolds.ExpireAsync(fixture.Db, CancellationToken.None);

        Assert.Equal(1, expired);
        var ticket = await fixture.Db.Tickets.AsNoTracking().SingleAsync();
        Assert.Equal(TicketStatus.Cancelled, ticket.Status);
        var history = await fixture.Db.TicketStatusHistory.AsNoTracking().SingleAsync();
        Assert.Equal(TicketStatus.Pending, history.PreviousStatus);
        Assert.Equal(TicketStatus.Cancelled, history.Status);
    }

    [Fact]
    public async Task ExpireAsync_KeepsPendingTicketsYoungerThanTenMinutesAndPaidTickets()
    {
        await using var fixture = await CreateDatabaseAsync();
        await AddTicketAsync(fixture, TicketStatus.Pending, DateTime.UtcNow.AddMinutes(-9), "1-1");
        await AddTicketAsync(fixture, TicketStatus.Paid, DateTime.UtcNow.AddHours(-1), "1-2");

        var expired = await TicketHolds.ExpireAsync(fixture.Db, CancellationToken.None);

        Assert.Equal(0, expired);
        var tickets = await fixture.Db.Tickets.AsNoTracking().OrderBy(ticket => ticket.Id).ToListAsync();
        Assert.Equal(TicketStatus.Pending, tickets[0].Status);
        Assert.Equal(TicketStatus.Paid, tickets[1].Status);
    }

    [Fact]
    public async Task ExpireAsync_RemovesOnlyExpiredSeatHolds()
    {
        await using var fixture = await CreateDatabaseAsync();
        var now = DateTime.UtcNow;
        fixture.Db.SeatHolds.AddRange(
            new SeatHold { SessionId = 1, SeatNumber = "1-1", HoldToken = Guid.NewGuid().ToString(), ExpiresAt = now.AddSeconds(-1) },
            new SeatHold { SessionId = 1, SeatNumber = "1-2", HoldToken = Guid.NewGuid().ToString(), ExpiresAt = now.AddMinutes(1) });
        await fixture.Db.SaveChangesAsync();

        var expired = await TicketHolds.ExpireAsync(fixture.Db, CancellationToken.None);

        Assert.Equal(1, expired);
        Assert.Equal("1-2", (await fixture.Db.SeatHolds.AsNoTracking().SingleAsync()).SeatNumber);
    }

    private static async Task<SqliteAppDbFixture> CreateDatabaseAsync()
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.Add(new User { Id = 1, Email = "viewer@example.com" });
        var movie = new Movie { Id = 1, Title = "Test movie", Genre = "Drama", DurationMinutes = 90 };
        fixture.Db.Movies.Add(movie);
        fixture.Db.Sessions.Add(new Session
        {
            Id = 1,
            Movie = movie,
            StartTime = DateTime.UtcNow.AddDays(1),
            Hall = "A",
            Location = "Cinema",
            Price = 100
        });
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static async Task AddTicketAsync(SqliteAppDbFixture fixture, TicketStatus status, DateTime createdAt, string seat)
    {
        fixture.Db.Tickets.Add(new Ticket
        {
            SessionId = 1,
            UserId = 1,
            SeatNumber = seat,
            Status = status,
            CreatedAt = createdAt,
            OrderNumber = $"PT-{seat}"
        });
        await fixture.Db.SaveChangesAsync();
    }
}
