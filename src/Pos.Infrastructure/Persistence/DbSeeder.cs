using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pos.Domain.Entities;
using Pos.Domain.Enums;

namespace Pos.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PosDbContext>();

        // Opt-in for hosted demos. Deliberately outside the try/catch below:
        // a failed migration must stop startup instead of leaving an empty database.
        if (string.Equals(Environment.GetEnvironmentVariable("APPLY_MIGRATIONS"), "true", StringComparison.OrdinalIgnoreCase))
        {
            await db.Database.MigrateAsync();
            logger.LogInformation("Database migrations applied.");
        }

        try
        {
            await SeedManagerAsync(db, logger);
            await SeedDemoDataAsync(db, logger);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Database seeding skipped; database is not reachable.");
        }
    }

    private static async Task SeedManagerAsync(PosDbContext db, ILogger logger)
    {
        var email = (Environment.GetEnvironmentVariable("MANAGER_EMAIL")
                     ?? Environment.GetEnvironmentVariable("ADMIN_EMAIL"))?.Trim().ToLowerInvariant();
        var password = Environment.GetEnvironmentVariable("MANAGER_PASSWORD")
                       ?? Environment.GetEnvironmentVariable("ADMIN_PASSWORD");
        var name = Environment.GetEnvironmentVariable("MANAGER_NAME") ?? "Manager";

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (password.Length < 8)
        {
            logger.LogWarning("MANAGER_PASSWORD is shorter than 8 characters; manager seed skipped.");
            return;
        }

        if (await db.Users.AnyAsync(user => user.Email == email))
        {
            return;
        }

        db.Users.Add(new User
        {
            Name = name,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = UserRole.Manager,
        });

        await db.SaveChangesAsync();
        logger.LogInformation("Manager user {Email} seeded.", email);
    }

    private static async Task SeedDemoDataAsync(PosDbContext db, ILogger logger)
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("SEED_DEMO_DATA"), "true", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!await db.Categories.AnyAsync())
        {
            var food = new Category { Name = "Makanan", Description = "Menu utama" };
            var drink = new Category { Name = "Minuman", Description = "Minuman dingin dan panas" };

            db.Categories.AddRange(food, drink);
            db.Menus.AddRange(
                new Menu { Category = food, Name = "Nasi Goreng", Description = "Nasi goreng spesial", Price = 25_000 },
                new Menu { Category = food, Name = "Mie Goreng", Description = "Mie goreng spesial", Price = 22_000 },
                new Menu { Category = drink, Name = "Es Teh", Description = "Teh manis dingin", Price = 8_000 },
                new Menu { Category = drink, Name = "Kopi", Description = "Kopi hitam", Price = 15_000 });

            logger.LogInformation("Demo categories and menus seeded.");
        }

        if (!await db.DiningTables.AnyAsync())
        {
            for (var number = 1; number <= 6; number++)
            {
                db.DiningTables.Add(new DiningTable
                {
                    TableNumber = number.ToString("00"),
                    QrToken = Pos.Application.Common.SecureTokens.NewToken(),
                });
            }

            logger.LogInformation("Demo dining tables seeded.");
        }

        await db.SaveChangesAsync();
    }
}
