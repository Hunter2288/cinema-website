using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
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
        await SeedDemoCustomersAsync(context);
    }

    private static async Task SeedDemoCustomersAsync(AppDbContext context)
    {
        var samples = new (string First, string Last, string Phone, string Event, int Guests, RequestStatus Status, string Comment)[]
        {
            ("Анна", "Мельник", "+380 50 321 10 01", "День народження", 12, RequestStatus.New, "Плануємо сімейний вечір, будемо вдячні за затишну залу."),
            ("Максим", "Коваль", "+380 67 418 22 02", "Корпоратив", 28, RequestStatus.New, "Хочемо подивитися фільм командою після робочого дня."),
            ("Софія", "Шевченко", "+380 93 527 34 03", "День народження", 35, RequestStatus.UnderReview, "Потрібен мікрофон для короткого привітання і місце для торта."),
            ("Данило", "Бондар", "+380 63 636 46 04", "Романтичний вечір", 2, RequestStatus.UnderReview, "Готуємо сюрприз на річницю, бажано без інших гостей."),
            ("Ірина", "Ткачук", "+380 97 745 58 05", "Вечірка з друзями", 16, RequestStatus.Confirmed, "Будемо з друзями, просимо залишити час на спільне фото."),
            ("Артем", "Мороз", "+380 50 854 60 06", "Корпоратив", 42, RequestStatus.Confirmed, "Командний захід до завершення проєкту, потрібне розміщення рядами."),
            ("Марія", "Романюк", "+380 66 963 72 07", "День народження", 9, RequestStatus.Confirmed, "Невелике святкування для родини, без додаткового обладнання."),
            ("Олексій", "Лисенко", "+380 68 174 84 08", "Інше", 20, RequestStatus.Rejected, "Просимо провести показ у суботу ввечері для випускної групи."),
            ("Вікторія", "Савчук", "+380 95 285 96 09", "Романтичний вечір", 2, RequestStatus.Rejected, "Хотіли б забронювати зал для двох і додати квіти."),
            ("Назар", "Петренко", "+380 73 396 08 10", "Вечірка з друзями", 24, RequestStatus.New, "Плануємо зустріч однокурсників, цікавить вечірній сеанс.")
        };
        const string password = "DemoCinema2026!";
        var emails = Enumerable.Range(1, samples.Length).Select(index => $"demo{index:D2}@example.test").ToArray();
        var users = await context.Users.Where(user => emails.Contains(user.Email)).ToListAsync();
        var hasher = new PasswordHasher<User>();
        for (var index = 0; index < samples.Length; index++)
        {
            var email = emails[index];
            if (users.Any(user => user.Email == email)) continue;
            var sample = samples[index];
            var user = new User
            {
                FirstName = sample.First,
                LastName = sample.Last,
                Email = email,
                Phone = sample.Phone,
                Role = UserRole.Viewer
            };
            user.PasswordHash = hasher.HashPassword(user, password);
            users.Add(user);
            context.Users.Add(user);
        }
        await context.SaveChangesAsync();

        var allUserIds = users.Select(user => user.Id).ToArray();
        var existingRequests = await context.CorporateRequests.Where(request => request.UserId.HasValue && allUserIds.Contains(request.UserId.Value))
            .Select(request => request.UserId!.Value).ToListAsync();
        var movieIds = await context.Movies.Where(movie => movie.PublicationStatus == "Published")
            .OrderBy(movie => movie.Id).Select(movie => movie.Id).ToListAsync();
        var requestNow = DateTime.UtcNow;
        for (var index = 0; index < samples.Length; index++)
        {
            var user = users.Single(item => item.Email == emails[index]);
            if (existingRequests.Contains(user.Id) || movieIds.Count == 0) continue;
            var sample = samples[index];
            var locationType = index % 4 == 0 ? "restaurant" : index % 4 == 1 ? "custom" : "cinema";
            var address = locationType == "custom" ? $"м. Чернівці, вул. Кобилянської {20 + index}" : null;
            var location = locationType switch { "restaurant" => "Ресторан", "cinema" => "Кінозал", _ => address! };
            var desiredDate = requestNow.Date.AddDays(7 + index).AddHours(16 + index % 5);
            var estimatedPrice = (locationType == "cinema" ? 4500m : locationType == "restaurant" ? 6000m : 7500m)
                + Math.Max(0, sample.Guests - 20) * 50m;
            var request = new CorporateRequest
            {
                UserId = user.Id,
                MovieId = movieIds[(index * 2) % movieIds.Count],
                ContactName = $"{sample.First} {sample.Last}",
                ContactPhone = sample.Phone,
                ContactEmail = user.Email,
                LocationType = locationType,
                Location = location,
                EventType = sample.Event,
                GuestsCount = sample.Guests,
                DesiredDate = desiredDate,
                Comment = sample.Comment,
                EstimatedPrice = estimatedPrice,
                Status = sample.Status,
                CreatedAt = requestNow.AddDays(-index - 1)
            };
            context.CorporateRequests.Add(request);
            if (sample.Status != RequestStatus.New)
            {
                context.RequestStatusHistory.Add(new RequestStatusHistory
                {
                    Request = request,
                    PreviousStatus = sample.Status == RequestStatus.UnderReview ? RequestStatus.New : RequestStatus.UnderReview,
                    Status = sample.Status,
                    ChangedAt = requestNow.AddHours(-index - 1),
                    Reason = sample.Status == RequestStatus.Rejected ? "Демонстраційне рішення менеджера." : null
                });
            }
        }
        await context.SaveChangesAsync();

        var sessionGroups = await context.Sessions.AsNoTracking()
            .Where(session => session.StartTime > requestNow.AddDays(1) && movieIds.Contains(session.MovieId))
            .OrderBy(session => session.StartTime)
            .ToListAsync();
        var sessionsByMovie = sessionGroups.GroupBy(session => session.MovieId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var availableMovieIds = sessionsByMovie.Keys.OrderBy(id => id).ToArray();
        if (availableMovieIds.Length == 0) return;

        var sessionIds = sessionGroups.Select(session => session.Id).ToArray();
        var usedSeats = await context.Tickets.AsNoTracking().Where(ticket => sessionIds.Contains(ticket.SessionId)
                && ticket.Status != TicketStatus.Cancelled)
            .Select(ticket => new { ticket.SessionId, ticket.SeatNumber }).ToListAsync();
        var seatMap = usedSeats.GroupBy(ticket => ticket.SessionId)
            .ToDictionary(group => group.Key, group => group.Select(ticket => ticket.SeatNumber).ToHashSet(StringComparer.OrdinalIgnoreCase));
        var orderEmails = emails;
        var existingDemoOrders = await context.Tickets.Where(ticket => ticket.OrderNumber != null && ticket.OrderNumber.StartsWith("DEMO-STG-"))
            .Select(ticket => ticket.OrderNumber!).Distinct().ToListAsync();
        var ticketCountByUser = new[] { 2, 3, 2, 2, 3, 2, 2, 3, 2, 2 };
        var reviewTexts = new[]
        {
            "Дуже сподобалась атмосфера і якість зображення. Обов’язково прийдемо ще.",
            "Зручні місця, хороший звук і приємний персонал. Гарний вечір.",
            "Фільм залишив сильне враження, а зал був чистим і комфортним.",
            "Чудовий вибір для побачення. Особливо сподобався звук у залі.",
            "Купували квитки онлайн, усе пройшло швидко. Дякуємо команді кінотеатру.",
            "Гарний сервіс і зручний розклад. Плануємо наступний похід.",
            "Сподобались крісла та великий екран, дітям теж було цікаво.",
            "Приємне місце для відпочинку з друзями, обов’язково повернемось.",
            "Усе сподобалось: від купівлі квитків до перегляду фільму.",
            "Хороше кіно і затишний зал. Рекомендуємо друзям."
        };
        var ratings = new[] { 5, 4, 5, 5, 4, 5, 4, 3, 5, 4 };
        var reviews = await context.Reviews.Where(review => allUserIds.Contains(review.UserId))
            .Select(review => new { review.UserId, review.MovieId }).ToListAsync();

        for (var userIndex = 0; userIndex < samples.Length; userIndex++)
        {
            var user = users.Single(item => item.Email == orderEmails[userIndex]);
            int? firstMovieId = null;
            for (var ticketIndex = 0; ticketIndex < ticketCountByUser[userIndex]; ticketIndex++)
            {
                if (availableMovieIds.Length <= ticketIndex) break;
                var movieId = availableMovieIds[(userIndex * 2 + ticketIndex * 3) % availableMovieIds.Length];
                var orderNumber = $"DEMO-STG-{user.Id:D4}-{ticketIndex + 1}";
                if (existingDemoOrders.Contains(orderNumber)) { firstMovieId ??= movieId; continue; }
                var sessions = sessionsByMovie[movieId];
                var session = sessions[(userIndex + ticketIndex) % sessions.Count];
                if (!seatMap.TryGetValue(session.Id, out var taken)) seatMap[session.Id] = taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var seatOrdinal = Enumerable.Range(0, 40).FirstOrDefault(ordinal => !taken.Contains($"{ordinal / 8 + 1}-{ordinal % 8 + 1}"), -1);
                if (seatOrdinal < 0) continue;
                var seatNumber = $"{seatOrdinal / 8 + 1}-{seatOrdinal % 8 + 1}";
                taken.Add(seatNumber);
                var paidAt = requestNow.AddDays(-ticketIndex - 1);
                context.Tickets.Add(new Ticket
                {
                    SessionId = session.Id,
                    UserId = user.Id,
                    SeatNumber = seatNumber,
                    Status = TicketStatus.Paid,
                    OrderNumber = orderNumber,
                    Price = seatOrdinal / 8 + 1 == 5 ? session.Price * 1.5m : session.Price,
                    PaymentMethod = "card",
                    PaymentReference = $"DEMO-{user.Id:D4}-{ticketIndex + 1:D2}",
                    CreatedAt = paidAt,
                    PaidAt = paidAt,
                    ContactEmail = user.Email,
                    ContactPhone = user.Phone
                });
                firstMovieId ??= movieId;
                existingDemoOrders.Add(orderNumber);
            }

            if (firstMovieId.HasValue && !reviews.Any(review => review.UserId == user.Id && review.MovieId == firstMovieId.Value))
            {
                context.Reviews.Add(new Review
                {
                    UserId = user.Id,
                    MovieId = firstMovieId.Value,
                    Rating = ratings[userIndex],
                    Text = reviewTexts[userIndex],
                    CreatedAt = requestNow.AddDays(-userIndex - 2)
                });
            }
        }
        await context.SaveChangesAsync();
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
