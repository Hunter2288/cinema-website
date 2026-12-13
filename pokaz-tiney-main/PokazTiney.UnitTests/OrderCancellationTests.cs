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
    public async Task Cancel_RequestsFullCardRefundAndStoresSuccessfulResult()
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow.AddHours(4));
        var gateway = new TestRefundGateway();
        var result = await Controller(fixture, new TestEmailSender(), gateway)
            .Cancel("PT-CANCEL", new CancelOrderRequest("guest@example.com"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var refund = Assert.Single(fixture.Db.RefundRequests);
        Assert.Equal(RefundRequestStatus.Succeeded, refund.Status);
        Assert.Equal(105m, refund.Amount);
        Assert.Equal("UAH", refund.Currency);
        Assert.Equal("test-payment-id", refund.ProviderPaymentId);
        Assert.Equal(1, gateway.CallCount);
        Assert.Equal("2417662437", gateway.PaymentReference);
    }

    [Fact]
    public async Task Cancel_LeavesRefundPendingAndNotifiesActiveAdminsWhenGatewayFails()
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow.AddHours(4));
        fixture.Db.Users.Add(new User { Id = 2, Email = "admin@example.com", PasswordHash = "", Role = UserRole.Admin });
        await fixture.Db.SaveChangesAsync();
        var sender = new TestEmailSender();
        var gateway = new TestRefundGateway(new RefundGatewayResult(false, Error: "Gateway unavailable"));

        var result = await Controller(fixture, sender, gateway)
            .Cancel("PT-CANCEL", new CancelOrderRequest("guest@example.com"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var refund = Assert.Single(fixture.Db.RefundRequests);
        Assert.Equal(RefundRequestStatus.Pending, refund.Status);
        Assert.Equal("Gateway unavailable", refund.LastError);
        Assert.Equal(1, sender.SendCount);
        Assert.Equal("admin@example.com", sender.LastRecipient);
    }

    [Fact]
    public async Task Cancel_LeavesRefundPendingAndDoesNotCallGatewayWithoutPaymentReference()
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow.AddHours(4));
        var ticket = Assert.Single(fixture.Db.Tickets);
        ticket.PaymentReference = null;
        fixture.Db.Users.Add(new User { Id = 2, Email = "admin@example.com", PasswordHash = "", Role = UserRole.Admin });
        await fixture.Db.SaveChangesAsync();
        var sender = new TestEmailSender();
        var gateway = new TestRefundGateway();

        var result = await Controller(fixture, sender, gateway)
            .Cancel("PT-CANCEL", new CancelOrderRequest("guest@example.com"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var refund = Assert.Single(fixture.Db.RefundRequests);
        Assert.Equal(RefundRequestStatus.Pending, refund.Status);
        Assert.Contains("transaction ID", refund.LastError);
        Assert.Equal(0, gateway.CallCount);
        Assert.Equal(1, sender.SendCount);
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
            PaymentMethod = "card",
            PaymentReference = "2417662437",
            Price = 100m
        });
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static OrdersController Controller(SqliteAppDbFixture fixture, TestEmailSender? sender = null, TestRefundGateway? gateway = null) => new(fixture.Db, sender ?? new TestEmailSender(), gateway ?? new TestRefundGateway(), new TestOrderPaymentGateway())
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    private sealed class TestEmailSender : IEmailSender
    {
        public int SendCount { get; private set; }
        public string? LastRecipient { get; private set; }
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct)
        {
            SendCount++;
            LastRecipient = recipient;
            return Task.FromResult(true);
        }
    }
}
