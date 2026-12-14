using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Pos.Domain.Entities;
using Pos.Domain.Enums;

namespace Pos.Infrastructure.Persistence;

public static class DbSeeder
{
    // Shared by all instances during deploy. Prevents concurrent migrate/seed on Vercel.
    private const long SeedLockId = 7_283_910_264_001;

    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PosDbContext>();

        var applyMigrations = string.Equals(
            Environment.GetEnvironmentVariable("APPLY_MIGRATIONS"), "true", StringComparison.OrdinalIgnoreCase);

        DatabaseGate? gate = null;
        if (db.Database.IsNpgsql())
        {
            try
            {
                gate = await DatabaseGate.AcquireAsync(db.Database.GetConnectionString(), logger);
            }
            catch (Exception exception) when (!applyMigrations)
            {
                logger.LogWarning(exception, "Database seeding skipped; database is not reachable.");
                return;
            }
        }

        try
        {
            // Deliberately outside the best-effort catch below: a failed migration must
            // stop startup instead of leaving the API running against an empty database.
            if (applyMigrations)
            {
                await db.Database.MigrateAsync();
                logger.LogInformation("Database migrations applied.");
            }

            await SeedManagerAsync(db, logger);
            await SeedDemoDataAsync(db, logger);
        }
        catch (Exception exception) when (!applyMigrations)
        {
            logger.LogWarning(exception, "Database seeding skipped; database is not reachable.");
        }
        finally
        {
            if (gate is not null)
            {
                await gate.DisposeAsync();
            }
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

    private sealed class DatabaseGate : IAsyncDisposable
    {
        private readonly NpgsqlConnection _connection;

        private DatabaseGate(NpgsqlConnection connection) => _connection = connection;

        public static async Task<DatabaseGate> AcquireAsync(string? connectionString, ILogger logger)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("DATABASE_URL is not set.");
            }

            var connection = new NpgsqlConnection(connectionString);
            try
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = $"SELECT pg_advisory_lock({SeedLockId});";
                await command.ExecuteNonQueryAsync();
                logger.LogInformation("Database seed lock acquired.");
                return new DatabaseGate(connection);
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = _connection.CreateCommand();
                command.CommandText = $"SELECT pg_advisory_unlock({SeedLockId});";
                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                await _connection.DisposeAsync();
            }
        }
    }
}
