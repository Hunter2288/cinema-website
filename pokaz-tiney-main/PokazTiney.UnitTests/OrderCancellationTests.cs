using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class OrderCancellationTests
{
    [Fact]
    public async Task Cancel_CancelsOrderMoreThanTwoHoursBeforeSession()
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow.AddHours(4));

        var result = await Controller(fixture).Cancel("PT-CANCEL", new CancelOrderRequest("guest@example.com"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(TicketStatus.Cancelled, Assert.Single(fixture.Db.Tickets).Status);
    }

    [Fact]
    public async Task Cancel_RejectsOrderWithinTwoHoursOfSession()
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow.AddHours(1).AddMinutes(59));

        var result = await Controller(fixture).Cancel("PT-CANCEL", new CancelOrderRequest("guest@example.com"), CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(TicketStatus.Paid, Assert.Single(fixture.Db.Tickets).Status);
    }

    [Fact]
    public async Task Cancel_RejectsWrongGuestEmail()
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow.AddHours(4));

        var result = await Controller(fixture).Cancel("PT-CANCEL", new CancelOrderRequest("other@example.com"), CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
        Assert.Equal(TicketStatus.Paid, Assert.Single(fixture.Db.Tickets).Status);
    }

    private static async Task<SqliteAppDbFixture> CreateOrderAsync(DateTime startTime)
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.Add(new User { Id = 1, Email = "guest@example.com", PasswordHash = "" });
        var movie = new Movie { Id = 1, Title = "Test movie", Genre = "Drama", DurationMinutes = 90 };
        fixture.Db.Movies.Add(movie);
        var session = new Session { Id = 1, Movie = movie, StartTime = startTime, Hall = "A", Location = "Cinema", Price = 100 };
        fixture.Db.Sessions.Add(session);
        fixture.Db.Tickets.Add(new Ticket
        {
            Id = 1,
            Session = session,
            UserId = 1,
            SeatNumber = "1-1",
            Status = TicketStatus.Paid,
            OrderNumber = "PT-CANCEL",
            ContactEmail = "guest@example.com",
            PaymentMethod = "card"
        });
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static OrdersController Controller(SqliteAppDbFixture fixture) => new(fixture.Db, new TestEmailSender())
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
