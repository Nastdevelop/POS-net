using Microsoft.EntityFrameworkCore;
using SpeedLearn.Data;
using SpeedLearn.Models;

namespace SpeedLearn.Services;

public static class DbSeeder
{
    /// <summary>
    /// Optionally creates an admin from ADMIN_EMAIL / ADMIN_PASSWORD.
    /// Seed failure (e.g. database down) must not stop the app from starting.
    /// </summary>
    public static async Task SeedAdminAsync(IServiceProvider services, ILogger logger)
    {
        var email = Environment.GetEnvironmentVariable("ADMIN_EMAIL")?.Trim().ToLowerInvariant();
        var password = Environment.GetEnvironmentVariable("ADMIN_PASSWORD");

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (password.Length < 8)
        {
            logger.LogWarning("ADMIN_PASSWORD is shorter than 8 characters; admin seed skipped.");
            return;
        }

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        try
        {
            if (await db.Users.AnyAsync(user => user.Email == email))
            {
                return;
            }

            db.Users.Add(new User
            {
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                Role = Roles.Admin,
            });

            await db.SaveChangesAsync();
            logger.LogInformation("Admin user {Email} seeded.", email);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Admin seed skipped; database is not reachable.");
        }
    }
}
