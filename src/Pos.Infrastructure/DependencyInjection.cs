using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Entities;
using Pos.Infrastructure.Authentication;
using Pos.Infrastructure.Payments;
using Pos.Infrastructure.Persistence;

namespace Pos.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPosInfrastructure(this IServiceCollection services)
    {
        var connectionString = DatabaseConnection.FromEnvironment();

        services.AddDbContext<PosDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IPosDbContext>(provider => provider.GetRequiredService<PosDbContext>());

        var jwtOptions = JwtOptions.FromEnvironment();
        services.AddSingleton(jwtOptions);
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        var gatewayOptions = PaymentGatewayOptions.FromEnvironment();
        services.AddSingleton(gatewayOptions);
        services.AddSingleton<IPaymentGateway, HmacPaymentGateway>();

        return services;
    }
}
