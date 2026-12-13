using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Data;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Security;

public static class AdminAccountBootstrapper
{
    public static async Task EnsureAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        var email = configuration["AdminAccount:Email"]?.Trim().ToLowerInvariant();
        var password = configuration["AdminAccount:Password"];
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password)) return;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Configure both AdminAccount:Email and AdminAccount:Password to bootstrap the first administrator.");
        if (!MailAddress.TryCreate(email, out var address) || !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("AdminAccount:Email must be a valid email address.");
        if (password.Length < 12)
            throw new InvalidOperationException("AdminAccount:Password must contain at least 12 characters.");

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var existing = await db.Users.SingleOrDefaultAsync(user => user.Email == email);
        if (existing is not null)
        {
            if (existing.Role != UserRole.Admin)
                throw new InvalidOperationException("The configured AdminAccount:Email already belongs to a non-admin user. Choose an unused email or grant the role through an existing administrator.");

            logger.LogInformation("Configured administrator account {AdminEmail} already exists; leaving its credentials unchanged.", email);
            return;
        }

        var admin = new User
        {
            FirstName = configuration["AdminAccount:FirstName"]?.Trim() is { Length: > 0 } firstName ? firstName : "Адміністратор",
            LastName = configuration["AdminAccount:LastName"]?.Trim() ?? string.Empty,
            Email = email,
            Role = UserRole.Admin
        };
        admin.PasswordHash = new PasswordHasher<User>().HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync();
        logger.LogInformation("Bootstrapped the first administrator account {AdminEmail}.", email);
    }
}
