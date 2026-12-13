using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pos.Application.Common;
using Pos.Infrastructure.Persistence;

namespace Pos.IntegrationTests;

public sealed class PosApiFactory : WebApplicationFactory<Program>
{
    public const string ManagerEmail = "manager@pos.test";
    public const string ManagerPassword = "ManagerPass123!";
    public const string WebhookSecret = "integration-webhook-secret";

    private readonly string _databaseName = $"pos-tests-{Guid.NewGuid():N}";

    static PosApiFactory()
    {
        // Program reads these at startup. .env values never overwrite existing variables,
        // so the test process stays isolated from local developer settings.
        Environment.SetEnvironmentVariable(
            "DATABASE_URL",
            "Host=localhost;Port=5432;Database=pos_tests;Username=postgres;Password=postgres");
        Environment.SetEnvironmentVariable("JWT_KEY", "integration-test-signing-key-of-32-chars-min");
        Environment.SetEnvironmentVariable("MANAGER_EMAIL", ManagerEmail);
        Environment.SetEnvironmentVariable("MANAGER_PASSWORD", ManagerPassword);
        Environment.SetEnvironmentVariable("MANAGER_NAME", "Test Manager");
        Environment.SetEnvironmentVariable("SEED_DEMO_DATA", "false");
        Environment.SetEnvironmentVariable("PAYMENT_PROVIDER", "Simulated");
        Environment.SetEnvironmentVariable("PAYMENT_WEBHOOK_SECRET", WebhookSecret);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<PosDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<PosDbContext>>();
            services.RemoveAll<PosDbContext>();
            services.RemoveAll<IPosDbContext>();

            services.AddDbContext<PosDbContext>(options => options.UseInMemoryDatabase(_databaseName));
            services.AddScoped<IPosDbContext>(provider => provider.GetRequiredService<PosDbContext>());
        });
    }
}
