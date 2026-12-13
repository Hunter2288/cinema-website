using System.Collections;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class OwnerAccessTests
{
    [Fact]
    public async Task GetProfile_ReturnsCurrentUsersProfile()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.Add(new User { Id = 1, FirstName = "First", Email = "first@example.com" });
        await fixture.Db.SaveChangesAsync();
        var controller = new UsersController(fixture.Db) { ControllerContext = ContextFor("1") };

        var result = await controller.Get(1, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task GetProfile_ForbidsAnotherUsersProfile()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var controller = new UsersController(fixture.Db) { ControllerContext = ContextFor("1") };

        var result = await controller.Get(2, CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task ListOrders_ForbidsAnotherUsersId()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var controller = new OrdersController(fixture.Db, new TestEmailSender(), new TestRefundGateway(), new TestOrderPaymentGateway()) { ControllerContext = ContextFor("1") };

        var result = await controller.List(2, CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task ListOrders_ReturnsOnlyCurrentUsersOrders()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.AddRange(new User { Id = 1, Email = "one@example.com" }, new User { Id = 2, Email = "two@example.com" });
        var movie = new Movie { Id = 1, Title = "Test movie", Genre = "Drama", DurationMinutes = 90 };
        var session = new Session { Id = 1, Movie = movie, StartTime = DateTime.UtcNow.AddDays(1), Hall = "A", Location = "Cinema", Price = 100 };
        fixture.Db.Movies.Add(movie);
        fixture.Db.Sessions.Add(session);
        fixture.Db.Tickets.AddRange(
            new Ticket { Id = 1, Session = session, UserId = 1, SeatNumber = "1-1", Status = TicketStatus.Paid, OrderNumber = "PT-ONE" },
            new Ticket { Id = 2, Session = session, UserId = 2, SeatNumber = "1-2", Status = TicketStatus.Paid, OrderNumber = "PT-TWO" });
        await fixture.Db.SaveChangesAsync();
        var controller = new OrdersController(fixture.Db, new TestEmailSender(), new TestRefundGateway(), new TestOrderPaymentGateway()) { ControllerContext = ContextFor("1") };

        var result = await controller.List(1, CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(result);
        Assert.Single(Assert.IsAssignableFrom<IEnumerable>(response.Value));
    }

    private static ControllerContext ContextFor(string userId) => new()
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "test"))
        }
    };

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}
