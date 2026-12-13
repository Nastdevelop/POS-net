using Pos.Domain.Enums;

namespace Pos.Domain.Entities;

public class CashTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public CashTransactionType Type { get; set; }

    public decimal Amount { get; set; }

    public required string Description { get; set; }

    public Guid CreatedByUserId { get; set; }

    public User? CreatedByUser { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? VoidedAt { get; set; }

    public Guid? VoidedByUserId { get; set; }

    public string? VoidReason { get; set; }
}
