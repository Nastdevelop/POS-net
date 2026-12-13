namespace Pos.Domain.Entities;

public class Receipt
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }

    public Order? Order { get; set; }

    public Guid PaymentId { get; set; }

    public Payment? Payment { get; set; }

    public required string ReceiptNumber { get; set; }

    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
