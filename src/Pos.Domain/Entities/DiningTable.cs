namespace Pos.Domain.Entities;

public class DiningTable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string TableNumber { get; set; }

    public required string QrToken { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
