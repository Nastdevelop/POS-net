using System.Text.Json;
using Pos.Application.Common;
using Pos.Domain.Entities;

namespace Pos.Application.Services;

public sealed class AuditService(IPosDbContext db, ICurrentUser currentUser)
{
    public void Log(
        Guid? actorUserId,
        string action,
        string entityType,
        object entityId,
        string? description = null,
        object? metadata = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorUserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId.ToString() ?? string.Empty,
            Description = description,
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata),
            CorrelationId = currentUser.CorrelationId,
            CreatedAt = DateTime.UtcNow,
        });
    }
}
