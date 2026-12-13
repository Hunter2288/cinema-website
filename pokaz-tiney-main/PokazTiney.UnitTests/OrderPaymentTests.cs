using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class OrderPaymentTests
{
    [Theory]
    [InlineData("card", TicketStatus.Paid, 1)]
    [InlineData("wallet", TicketStatus.Paid, 1)]
    [InlineData("onsite", TicketStatus.Pending, 0)]
    public async Task Pay_UpdatesTicketsAccordingToPaymentMethod(string method, TicketStatus expectedStatus, int expectedEmails)
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow);
        var sender = new TestEmailSender();
        var result = await Controller(fixture, sender).Pay("PT-PAY", new PayRequest(method, "guest@example.com", null), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        var ticket = Assert.Single(fixture.Db.Tickets);
        Assert.Equal(expectedStatus, ticket.Status);
        Assert.Equal(method, ticket.PaymentMethod);
        Assert.Equal(expectedEmails, sender.SendCount);
        if (expectedStatus == TicketStatus.Paid) Assert.NotNull(ticket.PaidAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    public async Task Pay_RejectsUnsupportedMethodWithoutChangingTicket(string method)
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow);
        var result = await Controller(fixture, new TestEmailSender()).Pay(
            "PT-PAY", new PayRequest(method, "guest@example.com", null), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(TicketStatus.Pending, Assert.Single(fixture.Db.Tickets).Status);
    }

    [Fact]
    public async Task Pay_RejectsExpiredHold()
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow.AddMinutes(-10));
        var sender = new TestEmailSender();

        var result = await Controller(fixture, sender).Pay(
            "PT-PAY", new PayRequest("card", "guest@example.com", null), CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
        var ticket = Assert.Single(fixture.Db.Tickets);
        await fixture.Db.Entry(ticket).ReloadAsync();
        Assert.Equal(TicketStatus.Cancelled, ticket.Status);
        Assert.Equal(0, sender.SendCount);
    }

    private static async Task<SqliteAppDbFixture> CreateOrderAsync(DateTime createdAt)
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.Add(new User { Id = 1, Email = "guest@example.com", PasswordHash = "" });
        var movie = new Movie { Id = 1, Title = "Test movie", Genre = "Drama", DurationMinutes = 90 };
        var session = new Session { Id = 1, Movie = movie, StartTime = DateTime.UtcNow.AddDays(1), Hall = "A", Location = "Cinema", Price = 100 };
        fixture.Db.Movies.Add(movie);
        fixture.Db.Sessions.Add(session);
        fixture.Db.Tickets.Add(new Ticket
        {
            Id = 1,
            Session = session,
            UserId = 1,
            SeatNumber = "1-1",
            Status = TicketStatus.Pending,
            CreatedAt = createdAt,
            OrderNumber = "PT-PAY",
            ContactEmail = "guest@example.com",
            Price = 100
        });
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static OrdersController Controller(SqliteAppDbFixture fixture, TestEmailSender sender) => new(fixture.Db, sender, new TestRefundGateway())
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    private sealed class TestEmailSender : IEmailSender
    {
        public int SendCount { get; private set; }

        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct)
        {
            SendCount++;
            return Task.FromResult(true);
        }
    }
}
