using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class OrderPaymentTests
{
    private static readonly JsonSerializerOptions WebJson = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [Fact]
    public async Task UnconfiguredPaymentGatewayFailsClosed()
    {
        var result = await new UnavailableOrderPaymentGateway().PayAsync(
            "PT-PAY", "card", 105m, "UAH", "guest@example.com", CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("недоступна", result.Error);
    }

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
    [InlineData(false, "Pending")]
    [InlineData(true, "Paid")]
    public async Task PublicAvailability_ReflectsPaymentConfirmation(bool confirmPayment, string expectedStatus)
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow);
        if (confirmPayment)
        {
            var payment = await Controller(fixture, new TestEmailSender()).Pay(
                "PT-PAY", new PayRequest("card", "guest@example.com", null), CancellationToken.None);
            var order = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(payment).Value, WebJson);
            Assert.Equal("Paid", order.GetProperty("status").GetString());
        }

        var availability = await new TicketsController(fixture.Db).GetAvailability(1, null, CancellationToken.None);
        var rows = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(availability).Value, WebJson)
            .EnumerateArray().ToList();

        Assert.Equal(expectedStatus, Assert.Single(rows).GetProperty("status").GetString());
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

    [Fact]
    public async Task Pay_WhenGatewayDeclines_LeavesOrderPendingAndDoesNotSendTickets()
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow);
        var sender = new TestEmailSender();
        var gateway = new TestOrderPaymentGateway
        {
            Result = new OrderPaymentResult(false, Error: "Card was declined. Try again.")
        };

        var createdAt = Assert.Single(fixture.Db.Tickets).CreatedAt;
        var result = await Controller(fixture, sender, gateway).Pay(
            "PT-PAY", new PayRequest("card", "guest@example.com", null), CancellationToken.None);

        var error = Assert.IsType<ContentResult>(result);
        Assert.Equal(StatusCodes.Status402PaymentRequired, error.StatusCode);
        Assert.Contains("declined", error.Content);
        var ticket = Assert.Single(fixture.Db.Tickets);
        Assert.Equal(TicketStatus.Pending, ticket.Status);
        Assert.Null(ticket.PaymentMethod);
        Assert.Null(ticket.PaidAt);
        Assert.Equal(createdAt, ticket.CreatedAt);
        Assert.Equal(0, sender.SendCount);
    }

    [Fact]
    public async Task Pay_AllowsRetryAfterGatewayDeclineWhileHoldIsActive()
    {
        await using var fixture = await CreateOrderAsync(DateTime.UtcNow);
        var sender = new TestEmailSender();
        var gateway = new TestOrderPaymentGateway
        {
            Result = new OrderPaymentResult(false, Error: "Card was declined. Try again.")
        };
        var controller = Controller(fixture, sender, gateway);
        var request = new PayRequest("card", "guest@example.com", null);

        var declined = await controller.Pay("PT-PAY", request, CancellationToken.None);
        gateway.Result = new OrderPaymentResult(true, "2417662437");
        var retried = await controller.Pay("PT-PAY", request, CancellationToken.None);

        Assert.IsType<ContentResult>(declined);
        Assert.IsType<OkObjectResult>(retried);
        var ticket = Assert.Single(fixture.Db.Tickets);
        Assert.Equal(TicketStatus.Paid, ticket.Status);
        Assert.Equal("2417662437", ticket.PaymentReference);
        Assert.Equal(2, gateway.CallCount);
        Assert.Equal(1, sender.SendCount);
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

    private static OrdersController Controller(SqliteAppDbFixture fixture, TestEmailSender sender, TestOrderPaymentGateway? paymentGateway = null) =>
        new(fixture.Db, sender, new TestRefundGateway(), paymentGateway ?? new TestOrderPaymentGateway())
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
