using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class DoubleBookingTests
{
    [Theory]
    [InlineData(TicketStatus.Pending)]
    [InlineData(TicketStatus.Paid)]
    public async Task Create_RejectsSeatWithAnActiveTicket(TicketStatus existingStatus)
    {
        await using var fixture = await CreateDatabaseAsync(existingStatus);

        var result = await Controller(fixture).Create(Request(), CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
        Assert.Single(fixture.Db.Tickets);
    }

    [Fact]
    public async Task Create_RejectsSeatHeldByAnotherToken()
    {
        await using var fixture = await CreateDatabaseAsync(null);
        fixture.Db.SeatHolds.Add(new SeatHold
        {
            SessionId = 1,
            SeatNumber = "1-1",
            HoldToken = Guid.NewGuid().ToString(),
            ExpiresAt = DateTime.UtcNow.AddMinutes(5)
        });
        await fixture.Db.SaveChangesAsync();

        var result = await Controller(fixture).Create(Request(holdToken: Guid.NewGuid().ToString()), CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
        Assert.Empty(fixture.Db.Tickets);
    }

    [Fact]
    public async Task Create_AllowsSeatReleasedByCancelledTicket()
    {
        await using var fixture = await CreateDatabaseAsync(TicketStatus.Cancelled);

        var result = await Controller(fixture).Create(Request(), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(2, await fixture.Db.Tickets.CountAsync());
        Assert.Single(await fixture.Db.Tickets.Where(ticket => ticket.Status == TicketStatus.Pending).ToListAsync());
    }

    [Fact]
    public async Task Create_RejectsMalformedSeatBeforeBooking()
    {
        await using var fixture = await CreateDatabaseAsync(null);

        var result = await Controller(fixture).Create(Request("row-one"), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(fixture.Db.Tickets);
    }

    private static async Task<SqliteAppDbFixture> CreateDatabaseAsync(TicketStatus? existingStatus)
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.Add(new User { Id = 1, Email = "guest@example.com", PasswordHash = "" });
        var movie = new Movie { Id = 1, Title = "Test movie", Genre = "Drama", DurationMinutes = 90 };
        fixture.Db.Movies.Add(movie);
        var session = new Session { Id = 1, Movie = movie, StartTime = DateTime.UtcNow.AddDays(1), Hall = "A", Location = "Cinema", Price = 100 };
        fixture.Db.Sessions.Add(session);
        if (existingStatus.HasValue)
        {
            fixture.Db.Tickets.Add(new Ticket
            {
                Id = 1,
                Session = session,
                UserId = 1,
                SeatNumber = "1-1",
                Status = existingStatus.Value,
                OrderNumber = "PT-EXISTING",
                ContactEmail = "guest@example.com"
            });
        }
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static OrdersController Controller(SqliteAppDbFixture fixture) => new(fixture.Db, new TestEmailSender(), new TestRefundGateway(), new TestOrderPaymentGateway())
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    private static CreateOrderRequest Request(string seat = "1-1", string? holdToken = null) =>
        new(1, [seat], null, "guest@example.com", "+380000000000", holdToken);

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
