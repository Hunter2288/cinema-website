using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;

namespace PokazTiney.UnitTests;

public class StagingDataSeederTests
{
    [Fact]
    public async Task SeedStagingDataAsync_CreatesTenDemoCustomersAndIsIdempotent()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var movies = Enumerable.Range(1, 4).Select(index => new Movie
        {
            Title = $"Фільм {index}",
            Description = "Опис",
            Genre = "Драма",
            DurationMinutes = 110
        }).ToArray();
        fixture.Db.Movies.AddRange(movies);
        await fixture.Db.SaveChangesAsync();
        var start = DateTime.UtcNow.AddDays(14);
        fixture.Db.Sessions.AddRange(movies.Select((movie, index) => new Session
        {
            MovieId = movie.Id,
            StartTime = start.AddHours(index),
            Hall = $"Зал {index + 1}",
            Location = "Кінотеатр Показ тіней",
            Price = 150
        }));
        await fixture.Db.SaveChangesAsync();
        var configuration = new ConfigurationBuilder().Build();

        await StagingDataSeeder.SeedStagingDataAsync(fixture.Db, configuration);
        await StagingDataSeeder.SeedStagingDataAsync(fixture.Db, configuration);

        var demoUsers = await fixture.Db.Users.Where(user => user.Email.StartsWith("demo") && user.Email.EndsWith("@example.test")).ToListAsync();
        Assert.Equal(10, demoUsers.Count);
        Assert.All(demoUsers, user => Assert.Equal(UserRole.Viewer, user.Role));
        Assert.Equal(10, await fixture.Db.CorporateRequests.CountAsync(request => request.UserId.HasValue && demoUsers.Select(user => user.Id).Contains(request.UserId.Value)));
        Assert.Equal(3, await fixture.Db.CorporateRequests.CountAsync(request => request.Status == RequestStatus.New));
        Assert.Equal(2, await fixture.Db.CorporateRequests.CountAsync(request => request.Status == RequestStatus.UnderReview));
        Assert.Equal(3, await fixture.Db.CorporateRequests.CountAsync(request => request.Status == RequestStatus.Confirmed));
        Assert.Equal(2, await fixture.Db.CorporateRequests.CountAsync(request => request.Status == RequestStatus.Rejected));
        Assert.Equal(23, await fixture.Db.Tickets.CountAsync());
        Assert.Equal(10, await fixture.Db.Reviews.CountAsync());

        var demoTickets = await fixture.Db.Tickets.Include(ticket => ticket.Session).Where(ticket => demoUsers.Select(user => user.Id).Contains(ticket.UserId)).ToListAsync();
        foreach (var user in demoUsers)
        {
            var tickets = demoTickets.Where(ticket => ticket.UserId == user.Id).ToList();
            Assert.InRange(tickets.Count, 2, 3);
            Assert.Equal(tickets.Count, tickets.Select(ticket => ticket.Session.MovieId).Distinct().Count());
            Assert.All(tickets, ticket => Assert.Equal(TicketStatus.Paid, ticket.Status));
        }
    }
}
