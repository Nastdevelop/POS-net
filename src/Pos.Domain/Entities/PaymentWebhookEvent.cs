using Pos.Domain.Enums;

namespace Pos.Domain.Entities;

public class PaymentWebhookEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Provider { get; set; }

    public required string ProviderEventId { get; set; }

    public required string PayloadJson { get; set; }

    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ProcessedAt { get; set; }

    public WebhookProcessingStatus ProcessingStatus { get; set; } = WebhookProcessingStatus.Received;

    public string? ErrorMessage { get; set; }
}
