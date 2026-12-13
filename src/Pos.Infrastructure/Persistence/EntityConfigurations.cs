using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pos.Domain.Entities;

namespace Pos.Infrastructure.Persistence;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Name).HasMaxLength(150).IsRequired();
        builder.Property(user => user.Email).HasMaxLength(256).IsRequired();
        builder.Property(user => user.PasswordHash).HasMaxLength(256).IsRequired();
        builder.Property(user => user.Role).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(user => user.Email).IsUnique();
    }
}

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.HasKey(category => category.Id);
        builder.Property(category => category.Name).HasMaxLength(150).IsRequired();
        builder.Property(category => category.Description).HasMaxLength(1000);
    }
}

internal sealed class MenuConfiguration : IEntityTypeConfiguration<Menu>
{
    public void Configure(EntityTypeBuilder<Menu> builder)
    {
        builder.ToTable("menus");
        builder.HasKey(menu => menu.Id);
        builder.Property(menu => menu.Name).HasMaxLength(200).IsRequired();
        builder.Property(menu => menu.Description).HasMaxLength(2000);
        builder.Property(menu => menu.ImageUrl).HasMaxLength(1000);
        builder.Property(menu => menu.Price).HasPrecision(18, 2);
        builder.HasOne(menu => menu.Category)
            .WithMany(category => category.Menus)
            .HasForeignKey(menu => menu.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(menu => menu.CategoryId);
    }
}

internal sealed class DiningTableConfiguration : IEntityTypeConfiguration<DiningTable>
{
    public void Configure(EntityTypeBuilder<DiningTable> builder)
    {
        builder.ToTable("dining_tables");
        builder.HasKey(table => table.Id);
        builder.Property(table => table.TableNumber).HasMaxLength(50).IsRequired();
        builder.Property(table => table.QrToken).HasMaxLength(128).IsRequired();
        builder.HasIndex(table => table.TableNumber).IsUnique();
        builder.HasIndex(table => table.QrToken).IsUnique();
    }
}

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(order => order.Id);
        builder.Property(order => order.OrderNumber).HasMaxLength(64).IsRequired();
        builder.Property(order => order.OrderType).HasConversion<string>().HasMaxLength(32);
        builder.Property(order => order.Source).HasConversion<string>().HasMaxLength(32);
        builder.Property(order => order.OrderStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(order => order.Subtotal).HasPrecision(18, 2);
        builder.Property(order => order.DiscountTotal).HasPrecision(18, 2);
        builder.Property(order => order.GrandTotal).HasPrecision(18, 2);
        builder.Property(order => order.CustomerAccessTokenHash).HasMaxLength(64);
        builder.HasIndex(order => order.OrderNumber).IsUnique();
        builder.HasIndex(order => order.CreatedAt);
        builder.HasIndex(order => order.OrderStatus);
        builder.HasOne(order => order.Table)
            .WithMany(table => table.Orders)
            .HasForeignKey(order => order.TableId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(order => order.CreatedByUser)
            .WithMany()
            .HasForeignKey(order => order.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.MenuNameSnapshot).HasMaxLength(200).IsRequired();
        builder.Property(item => item.UnitPriceSnapshot).HasPrecision(18, 2);
        builder.Property(item => item.LineTotal).HasPrecision(18, 2);
        builder.Property(item => item.Notes).HasMaxLength(500);
        builder.HasOne(item => item.Order)
            .WithMany(order => order.Items)
            .HasForeignKey(item => item.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(item => item.Menu)
            .WithMany()
            .HasForeignKey(item => item.MenuId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.HasKey(payment => payment.Id);
        builder.Property(payment => payment.Method).HasConversion<string>().HasMaxLength(32);
        builder.Property(payment => payment.PaymentStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(payment => payment.Provider).HasMaxLength(64);
        builder.Property(payment => payment.ProviderReference).HasMaxLength(200);
        builder.Property(payment => payment.Amount).HasPrecision(18, 2);
        builder.HasIndex(payment => payment.ProviderReference).IsUnique();
        builder.HasOne(payment => payment.Order)
            .WithMany(order => order.Payments)
            .HasForeignKey(payment => payment.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(payment => payment.ConfirmedByUser)
            .WithMany()
            .HasForeignKey(payment => payment.ConfirmedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReceiptConfiguration : IEntityTypeConfiguration<Receipt>
{
    public void Configure(EntityTypeBuilder<Receipt> builder)
    {
        builder.ToTable("receipts");
        builder.HasKey(receipt => receipt.Id);
        builder.Property(receipt => receipt.ReceiptNumber).HasMaxLength(64).IsRequired();
        builder.HasIndex(receipt => receipt.ReceiptNumber).IsUnique();
        builder.HasIndex(receipt => receipt.PaymentId).IsUnique();
        builder.HasIndex(receipt => receipt.OrderId).IsUnique();
        builder.HasOne(receipt => receipt.Payment)
            .WithOne(payment => payment.Receipt)
            .HasForeignKey<Receipt>(receipt => receipt.PaymentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(receipt => receipt.Order)
            .WithMany()
            .HasForeignKey(receipt => receipt.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CashTransactionConfiguration : IEntityTypeConfiguration<CashTransaction>
{
    public void Configure(EntityTypeBuilder<CashTransaction> builder)
    {
        builder.ToTable("cash_transactions");
        builder.HasKey(transaction => transaction.Id);
        builder.Property(transaction => transaction.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(transaction => transaction.Amount).HasPrecision(18, 2);
        builder.Property(transaction => transaction.Description).HasMaxLength(500).IsRequired();
        builder.Property(transaction => transaction.VoidReason).HasMaxLength(500);
        builder.HasIndex(transaction => transaction.CreatedAt);
        builder.HasOne(transaction => transaction.CreatedByUser)
            .WithMany()
            .HasForeignKey(transaction => transaction.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.ToTable("order_status_histories");
        builder.HasKey(history => history.Id);
        builder.Property(history => history.FromStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(history => history.ToStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(history => history.Note).HasMaxLength(500);
        builder.HasOne(history => history.Order)
            .WithMany(order => order.StatusHistories)
            .HasForeignKey(history => history.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(history => history.ChangedByUser)
            .WithMany()
            .HasForeignKey(history => history.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(history => history.OrderId);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");
        builder.HasKey(log => log.Id);
        builder.Property(log => log.Action).HasMaxLength(100).IsRequired();
        builder.Property(log => log.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(log => log.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(log => log.Description).HasMaxLength(1000);
        builder.Property(log => log.MetadataJson).HasColumnType("jsonb");
        builder.Property(log => log.CorrelationId).HasMaxLength(100);
        builder.HasOne(log => log.ActorUser)
            .WithMany()
            .HasForeignKey(log => log.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(log => log.CreatedAt);
        builder.HasIndex(log => new { log.EntityType, log.EntityId });
    }
}

internal sealed class PaymentWebhookEventConfiguration : IEntityTypeConfiguration<PaymentWebhookEvent>
{
    public void Configure(EntityTypeBuilder<PaymentWebhookEvent> builder)
    {
        builder.ToTable("payment_webhook_events");
        builder.HasKey(webhookEvent => webhookEvent.Id);
        builder.Property(webhookEvent => webhookEvent.Provider).HasMaxLength(64).IsRequired();
        builder.Property(webhookEvent => webhookEvent.ProviderEventId).HasMaxLength(200).IsRequired();
        builder.Property(webhookEvent => webhookEvent.PayloadJson).HasColumnType("jsonb").IsRequired();
        builder.Property(webhookEvent => webhookEvent.ProcessingStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(webhookEvent => webhookEvent.ErrorMessage).HasMaxLength(1000);
        builder.HasIndex(webhookEvent => new { webhookEvent.Provider, webhookEvent.ProviderEventId }).IsUnique();
        builder.HasIndex(webhookEvent => webhookEvent.ReceivedAt);
    }
}
