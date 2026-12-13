using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class TicketEmailTests
{
    [Fact]
    public async Task Pay_SendsTicketEmailWithOrderMovieAndSeatDetails()
    {
        await using var fixture = await CreateOrderAsync();
        var sender = new CapturingEmailSender();

        var result = await Controller(fixture, sender).Pay(
            "PT-TICKET", new PayRequest("card", "guest@example.com", null), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("guest@example.com", sender.Recipient);
        Assert.Contains("PT-TICKET", sender.HtmlBody);
        Assert.Contains("Aurora", sender.HtmlBody);
        Assert.Contains("1-1", sender.HtmlBody);
    }

    [Fact]
    public async Task Pay_DoesNotSendDuplicateTicketEmailForAlreadyPaidOrder()
    {
        await using var fixture = await CreateOrderAsync();
        var sender = new CapturingEmailSender();
        var controller = Controller(fixture, sender);
        await controller.Pay("PT-TICKET", new PayRequest("card", "guest@example.com", null), CancellationToken.None);

        var result = await controller.Pay("PT-TICKET", new PayRequest("card", "guest@example.com", null), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(1, sender.SendCount);
    }

    private static async Task<SqliteAppDbFixture> CreateOrderAsync()
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.Add(new User { Id = 1, Email = "guest@example.com", PasswordHash = "" });
        var movie = new Movie { Id = 1, Title = "Aurora", Genre = "Drama", DurationMinutes = 90 };
        fixture.Db.Movies.Add(movie);
        var session = new Session { Id = 1, Movie = movie, StartTime = DateTime.UtcNow.AddDays(1), Hall = "A", Location = "Cinema", Price = 100 };
        fixture.Db.Sessions.Add(session);
        fixture.Db.Tickets.Add(new Ticket
        {
            Id = 1,
            Session = session,
            UserId = 1,
            SeatNumber = "1-1",
            Status = TicketStatus.Pending,
            OrderNumber = "PT-TICKET",
            ContactEmail = "guest@example.com",
            Price = 100
        });
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static OrdersController Controller(SqliteAppDbFixture fixture, CapturingEmailSender sender) => new(fixture.Db, sender, new TestRefundGateway(), new TestOrderPaymentGateway())
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    private sealed class CapturingEmailSender : IEmailSender
    {
        public int SendCount { get; private set; }
        public string? Recipient { get; private set; }
        public string? HtmlBody { get; private set; }

        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct)
        {
            SendCount++;
            Recipient = recipient;
            HtmlBody = htmlBody;
            return Task.FromResult(true);
        }
    }
}
