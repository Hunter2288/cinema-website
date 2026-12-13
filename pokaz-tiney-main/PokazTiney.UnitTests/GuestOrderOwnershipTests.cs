using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class GuestOrderOwnershipTests
{
    [Fact]
    public async Task RegisteredAccountCannotAccessGuestOrderUsingEmailAlone()
    {
        await using var fixture = await CreateOrderDatabaseAsync();
        var controller = CreateController(fixture.Db, null, null);

        var result = await controller.Get("PT-GUEST", "guest@example.com", CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task RegisteredAccountCanAccessItsOwnOrderByIdentity()
    {
        await using var fixture = await CreateOrderDatabaseAsync();
        var controller = CreateController(fixture.Db, "1", "guest@example.com");

        var result = await controller.Get("PT-GUEST", null, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task DifferentAccountCannotUseMatchingEmailClaimToAccessOrder()
    {
        await using var fixture = await CreateOrderDatabaseAsync();
        fixture.Db.Users.Add(new User { Id = 2, Email = "other@example.com", PasswordHash = "hash" });
        await fixture.Db.SaveChangesAsync();
        var controller = CreateController(fixture.Db, "2", "guest@example.com");

        var result = await controller.Get("PT-GUEST", "guest@example.com", CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
    }

    private static async Task<SqliteAppDbFixture> CreateOrderDatabaseAsync()
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.Add(new User { Id = 1, Email = "guest@example.com", PasswordHash = "registered-password-hash" });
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
            Status = TicketStatus.Paid,
            OrderNumber = "PT-GUEST",
            ContactEmail = "guest@example.com",
            Price = 100,
            PaymentMethod = "card"
        });
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static OrdersController CreateController(PokazTiney.Api.Data.AppDbContext db, string? userId, string? email)
    {
        var claims = new List<Claim>();
        if (userId is not null) claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
        if (email is not null) claims.Add(new Claim(ClaimTypes.Name, email));
        return new OrdersController(db, new TestEmailSender(), new TestRefundGateway(), new TestOrderPaymentGateway())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims, userId is null ? null : "test"))
                }
            }
        };
    }

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
