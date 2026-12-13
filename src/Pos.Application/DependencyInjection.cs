using Microsoft.Extensions.DependencyInjection;
using Pos.Application.Services;

namespace Pos.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPosApplication(this IServiceCollection services)
    {
        services.AddScoped<AuditService>();
        services.AddScoped<AuthService>();
        services.AddScoped<CashierService>();
        services.AddScoped<CategoryService>();
        services.AddScoped<MenuService>();
        services.AddScoped<TableService>();
        services.AddScoped<OrderService>();
        services.AddScoped<PaymentService>();
        services.AddScoped<ReceiptService>();
        services.AddScoped<CashTransactionService>();
        services.AddScoped<ReportService>();
        services.AddScoped<AuditQueryService>();

        return services;
    }
}
