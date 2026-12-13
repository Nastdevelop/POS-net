using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using SpeedLearn.Configuration;

namespace SpeedLearn.Data;

/// <summary>
/// Used by `dotnet ef` so migrations can read DATABASE_URL from .env / environment.
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        DotEnv.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(DatabaseConnection.FromEnvironment())
            .Options;

        return new AppDbContext(options);
    }
}
