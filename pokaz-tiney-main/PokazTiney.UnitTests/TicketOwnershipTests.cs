using System.Collections;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;

namespace PokazTiney.UnitTests;

public class TicketOwnershipTests
{
    [Fact]
    public async Task GetTickets_ReturnsOnlyTicketsBelongingToCurrentUser()
    {
        await using var fixture = await CreateDatabaseAsync();
        var controller = CreateController(fixture.Db, "1");

        var result = await controller.GetTickets(null, null, CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(result);
        Assert.Single(Assert.IsAssignableFrom<IEnumerable>(response.Value));
    }

    [Fact]
    public async Task GetTickets_RejectsAnotherUsersRequestedId()
    {
        await using var fixture = await CreateDatabaseAsync();
        var controller = CreateController(fixture.Db, "1");

        var result = await controller.GetTickets(null, 2, CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task GetTickets_RejectsMissingAuthenticatedUserId()
    {
        await using var fixture = await CreateDatabaseAsync();
        var controller = CreateController(fixture.Db, null);

        var result = await controller.GetTickets(null, null, CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
    }

    private static async Task<SqliteAppDbFixture> CreateDatabaseAsync()
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Users.AddRange(
            new User { Id = 1, Email = "one@example.com" },
            new User { Id = 2, Email = "two@example.com" });
        var movie = new Movie { Id = 1, Title = "Test movie", Genre = "Drama", DurationMinutes = 90 };
        var session = new Session { Id = 1, Movie = movie, StartTime = DateTime.UtcNow.AddDays(1), Hall = "A", Location = "Cinema", Price = 100 };
        fixture.Db.Movies.Add(movie);
        fixture.Db.Sessions.Add(session);
        fixture.Db.Tickets.AddRange(
            new Ticket { Id = 1, Session = session, UserId = 1, SeatNumber = "1-1", Status = TicketStatus.Paid },
            new Ticket { Id = 2, Session = session, UserId = 2, SeatNumber = "1-2", Status = TicketStatus.Paid });
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static TicketsController CreateController(PokazTiney.Api.Data.AppDbContext db, string? userId)
    {
        var identity = new ClaimsIdentity(userId is null
            ? Array.Empty<Claim>()
            : [new Claim(ClaimTypes.NameIdentifier, userId)], "test");
        return new TicketsController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }
}
