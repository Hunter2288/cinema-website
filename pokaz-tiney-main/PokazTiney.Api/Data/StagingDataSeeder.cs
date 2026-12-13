using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Data;

public static class StagingDataSeeder
{
    public static async Task SeedStagingDataAsync(AppDbContext context, IConfiguration configuration)
    {
        var catalog = RealMovieCatalog.Create();
        var existingDemoMovies = await context.Movies
            .Where(movie => movie.Title.StartsWith("Демо-фільм"))
            .OrderBy(movie => movie.Id)
            .ToListAsync();

        if (existingDemoMovies.Count == 0 && !await context.Movies.AnyAsync())
        {
            context.Movies.AddRange(catalog);
            await context.SaveChangesAsync();
            await CreateScheduleAsync(context, catalog);
        }
        else if (existingDemoMovies.Count > 0)
        {
            for (var index = 0; index < Math.Min(existingDemoMovies.Count, catalog.Count); index++)
                CopyMovie(catalog[index], existingDemoMovies[index]);

            foreach (var extraMovie in existingDemoMovies.Skip(catalog.Count))
                extraMovie.PublicationStatus = "Draft";

            if (existingDemoMovies.Count < catalog.Count)
                context.Movies.AddRange(catalog.Skip(existingDemoMovies.Count));

            await context.SaveChangesAsync();
        }

        await SeedManagerAsync(context, configuration);
    }

    private static void CopyMovie(Movie source, Movie target)
    {
        target.Title = source.Title;
        target.Description = source.Description;
        target.Genre = source.Genre;
        target.DurationMinutes = source.DurationMinutes;
        target.PosterUrl = source.PosterUrl;
        target.BackdropUrl = source.BackdropUrl;
        target.TrailerUrl = source.TrailerUrl;
        target.Rating = source.Rating;
        target.ReleaseDate = source.ReleaseDate;
        target.Director = source.Director;
        target.Cast = source.Cast;
        target.Language = source.Language;
        target.Format = source.Format;
        target.AgeRating = source.AgeRating;
        target.Country = source.Country;
        target.Year = source.Year;
        target.Stills = source.Stills;
        target.PublicationStatus = "Published";
    }

    private static async Task SeedManagerAsync(AppDbContext context, IConfiguration configuration)
    {
        var email = configuration["ManagerAccount:Email"]?.Trim().ToLowerInvariant();
        var password = configuration["ManagerAccount:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var manager = await context.Users.SingleOrDefaultAsync(user => user.Email == email);
        if (manager is null)
        {
            manager = new User
            {
                FirstName = configuration["ManagerAccount:FirstName"]?.Trim() ?? "Олексій",
                LastName = configuration["ManagerAccount:LastName"]?.Trim() ?? "Костенко",
                Email = email,
                Role = UserRole.Manager
            };
            manager.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<User>()
                .HashPassword(manager, password);
            context.Users.Add(manager);
            await context.SaveChangesAsync();
            return;
        }

        if (manager.Role != UserRole.Manager)
        {
            manager.Role = UserRole.Manager;
            await context.SaveChangesAsync();
        }
    }

    private static async Task CreateScheduleAsync(AppDbContext context, IReadOnlyList<Movie> movies)
    {
        var now = DateTime.UtcNow;
        var sessions = new List<Session>();
        for (var movieIndex = 0; movieIndex < movies.Count; movieIndex++)
        {
            for (var dayOffset = 0; dayOffset < 30; dayOffset++)
            {
                var count = 1 + (movieIndex + dayOffset) % 3;
                for (var sessionIndex = 0; sessionIndex < count; sessionIndex++)
                {
                    var startTime = now.Date.AddDays(dayOffset).AddHours(10 + (movieIndex * 2 + dayOffset * 3 + sessionIndex * 4) % 13);
                    if (startTime <= now) continue;
                    sessions.Add(new Session
                    {
                        MovieId = movies[movieIndex].Id,
                        StartTime = startTime,
                        Hall = $"Зал {1 + movieIndex % 3}",
                        Location = "Кінотеатр «Показ тіней»",
                        Price = 120 + (movieIndex + dayOffset) % 5 * 20
                    });
                }
            }
        }

        context.Sessions.AddRange(sessions);
        await context.SaveChangesAsync();
    }
}
