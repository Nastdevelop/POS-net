using Microsoft.EntityFrameworkCore;
using Pos.Domain.Entities;

namespace Pos.Application.Common;

/// <summary>
/// Persistence boundary implemented by the infrastructure layer. Keeping it here lets
/// application services stay free of Npgsql/EF provider details.
/// </summary>
public interface IPosDbContext
{
    DbSet<User> Users { get; }

    DbSet<Category> Categories { get; }

    DbSet<Menu> Menus { get; }

    DbSet<DiningTable> DiningTables { get; }

    DbSet<Order> Orders { get; }

    DbSet<OrderItem> OrderItems { get; }

    DbSet<Payment> Payments { get; }

    DbSet<Receipt> Receipts { get; }

    DbSet<CashTransaction> CashTransactions { get; }

    DbSet<OrderStatusHistory> OrderStatusHistories { get; }

    DbSet<AuditLog> AuditLogs { get; }

    DbSet<PaymentWebhookEvent> PaymentWebhookEvents { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
