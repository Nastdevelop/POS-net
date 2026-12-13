using Pos.Domain.Enums;

namespace Pos.Domain.Entities;

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }

    public Order? Order { get; set; }

    public PaymentMethod Method { get; set; }

    public string? Provider { get; set; }

    public string? ProviderReference { get; set; }

    public decimal Amount { get; set; }

    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;

    public DateTime? PaidAt { get; set; }

    public Guid? ConfirmedByUserId { get; set; }

    public User? ConfirmedByUser { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Receipt? Receipt { get; set; }
}
