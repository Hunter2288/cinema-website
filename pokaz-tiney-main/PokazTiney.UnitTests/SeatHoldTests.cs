using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;

namespace PokazTiney.UnitTests;

public class SeatHoldTests
{
    [Fact]
    public async Task Hold_CreatesHoldForAvailableSeat()
    {
        await using var fixture = await CreateDatabaseAsync(DateTime.UtcNow.AddDays(1));
        var token = Guid.NewGuid().ToString();

        var result = await Controller(fixture).Hold(new HoldSeatRequest(1, "1-1", token), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        var hold = await fixture.Db.SeatHolds.AsNoTracking().SingleAsync();
        Assert.Equal(token, hold.HoldToken);
        Assert.InRange(hold.ExpiresAt, DateTime.UtcNow.AddMinutes(9), DateTime.UtcNow.AddMinutes(10));
    }

    [Fact]
    public async Task Hold_RejectsSeatHeldByDifferentToken()
    {
        await using var fixture = await CreateDatabaseAsync(DateTime.UtcNow.AddDays(1));
        var controller = Controller(fixture);
        var originalToken = Guid.NewGuid().ToString();
        await controller.Hold(new HoldSeatRequest(1, "1-1", originalToken), CancellationToken.None);

        var result = await controller.Hold(new HoldSeatRequest(1, "1-1", Guid.NewGuid().ToString()), CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(originalToken, (await fixture.Db.SeatHolds.AsNoTracking().SingleAsync()).HoldToken);
    }

    [Fact]
    public async Task Hold_IsIdempotentForSameToken()
    {
        await using var fixture = await CreateDatabaseAsync(DateTime.UtcNow.AddDays(1));
        var controller = Controller(fixture);
        var token = Guid.NewGuid().ToString();
        var first = Assert.IsType<OkObjectResult>(await controller.Hold(new HoldSeatRequest(1, "1-1", token), CancellationToken.None));
        var firstExpiry = first.Value!.GetType().GetProperty("expiresAt")!.GetValue(first.Value);

        var second = await controller.Hold(new HoldSeatRequest(1, "1-1", token), CancellationToken.None);

        var secondExpiry = Assert.IsType<OkObjectResult>(second).Value!.GetType().GetProperty("expiresAt")!.GetValue(Assert.IsType<OkObjectResult>(second).Value);
        Assert.Equal(firstExpiry, secondExpiry);
        Assert.Single(fixture.Db.SeatHolds);
    }

    [Fact]
    public async Task Hold_RejectsPastSession()
    {
        await using var fixture = await CreateDatabaseAsync(DateTime.UtcNow.AddMinutes(-1));

        var result = await Controller(fixture).Hold(new HoldSeatRequest(1, "1-1", Guid.NewGuid().ToString()), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    private static async Task<SqliteAppDbFixture> CreateDatabaseAsync(DateTime startTime)
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        var movie = new Movie { Id = 1, Title = "Test movie", Genre = "Drama", DurationMinutes = 90 };
        fixture.Db.Movies.Add(movie);
        fixture.Db.Sessions.Add(new Session { Id = 1, Movie = movie, StartTime = startTime, Hall = "A", Location = "Cinema", Price = 100 });
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static TicketsController Controller(SqliteAppDbFixture fixture) => new(fixture.Db);
}
