using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Data;

public static class StagingDataSeeder
{
    public static async Task SeedStagingDataAsync(AppDbContext context)
    {
        if (await context.Movies.AnyAsync())
            return;

        var movies = Enumerable.Range(1, 50)
            .Select(number => new Movie
            {
                Title = $"Демо-фільм {number}",
                Description = $"Демонстраційний опис фільму {number}.",
                Genre = number % 2 == 0 ? "Комедія" : "Пригоди",
                DurationMinutes = 85 + number % 70,
                AgeRating = number % 3 == 0 ? "16+" : "12+",
                PublicationStatus = "Published",
                ReleaseDate = DateTime.UtcNow.Date,
                Year = DateTime.UtcNow.Year,
                Language = "Українська",
                Format = "2D",
                Country = "Україна"
            })
            .ToList();

        context.Movies.AddRange(movies);
        await context.SaveChangesAsync();

        var now = DateTime.UtcNow;
        var end = now.AddDays(30);
        var sessions = new List<Session>();

        for (var movieIndex = 0; movieIndex < movies.Count; movieIndex++)
        {
            for (var dayOffset = 0; dayOffset <= 30; dayOffset++)
            {
                var sessionCount = 1 + (movieIndex + dayOffset) % 3;
                for (var sessionIndex = 0; sessionIndex < sessionCount; sessionIndex++)
                {
                    var hour = 10 + (movieIndex * 2 + dayOffset * 3 + sessionIndex * 4) % 13;
                    var startTime = now.Date.AddDays(dayOffset).AddHours(hour);
                    if (startTime <= now || startTime > end)
                        continue;

                    sessions.Add(new Session
                    {
                        MovieId = movies[movieIndex].Id,
                        StartTime = startTime,
                        Hall = $"Зал {1 + movieIndex % 3}",
                        Location = "Демо-кінотеатр",
                        Price = 120 + (movieIndex + dayOffset) % 5 * 20
                    });
                }
            }
        }

        context.Sessions.AddRange(sessions);
        await context.SaveChangesAsync();
    }
}
