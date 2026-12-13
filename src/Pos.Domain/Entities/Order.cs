using Pos.Domain.Enums;

namespace Pos.Domain.Entities;

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string OrderNumber { get; set; }

    public OrderType OrderType { get; set; }

    public Guid? TableId { get; set; }

    public DiningTable? Table { get; set; }

    public OrderSource Source { get; set; }

    public string? CustomerAccessTokenHash { get; set; }

    public OrderStatus OrderStatus { get; set; } = OrderStatus.Pending;

    public decimal Subtotal { get; set; }

    public decimal DiscountTotal { get; set; }

    public decimal GrandTotal { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public User? CreatedByUser { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public ICollection<OrderStatusHistory> StatusHistories { get; set; } = new List<OrderStatusHistory>();
}
