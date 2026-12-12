using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;

namespace PokazTiney.UnitTests;

public class SessionCatalogTests
{
    [Fact]
    public async Task GetSessions_ReturnsPublishedSessionsInStartTimeOrder()
    {
        await using var fixture = await CreateDatabaseAsync(includeSessions: true);

        var result = await Controller(fixture).GetSessions(null, CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(result.Result);
        var sessions = Assert.IsAssignableFrom<IEnumerable<object>>(response.Value).ToList();
        Assert.Equal(2, sessions.Count);
        Assert.Equal(2, sessions[0].GetType().GetProperty("Id")!.GetValue(sessions[0]));
        Assert.Equal(1, sessions[1].GetType().GetProperty("Id")!.GetValue(sessions[1]));
    }

    [Fact]
    public async Task GetSessions_FiltersByMovieId()
    {
        await using var fixture = await CreateDatabaseAsync(includeSessions: true);

        var result = await Controller(fixture).GetSessions(1, CancellationToken.None);

        var sessions = Assert.IsAssignableFrom<IEnumerable<object>>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(2, sessions.Count());
        Assert.All(sessions, session => Assert.Equal(1, session.GetType().GetProperty("MovieId")!.GetValue(session)));
    }

    [Fact]
    public async Task GetSessions_ReturnsEmptyWhenNoSessionsExist()
    {
        await using var fixture = await CreateDatabaseAsync(includeSessions: false);

        var result = await Controller(fixture).GetSessions(null, CancellationToken.None);

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<object>>(Assert.IsType<OkObjectResult>(result.Result).Value));
    }

    private static async Task<SqliteAppDbFixture> CreateDatabaseAsync(bool includeSessions)
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        var published = new Movie { Id = 1, Title = "Published", Genre = "Drama", DurationMinutes = 90 };
        var draft = new Movie { Id = 2, Title = "Draft", Genre = "Action", DurationMinutes = 100, PublicationStatus = "Draft" };
        fixture.Db.Movies.AddRange(published, draft);
        if (includeSessions)
        {
            fixture.Db.Sessions.AddRange(
                Session(1, published, DateTime.UtcNow.AddDays(2)),
                Session(2, published, DateTime.UtcNow.AddDays(1)),
                Session(3, draft, DateTime.UtcNow.AddHours(1)));
        }
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static Session Session(int id, Movie movie, DateTime start) => new()
    {
        Id = id,
        Movie = movie,
        StartTime = start,
        Hall = "A",
        Location = "Cinema",
        Price = 100
    };

    private static SessionsController Controller(SqliteAppDbFixture fixture) => new(fixture.Db);
}
