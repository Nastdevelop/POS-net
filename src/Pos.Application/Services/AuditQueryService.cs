using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;

namespace Pos.Application.Services;

public sealed class AuditQueryService(IPosDbContext db)
{
    public async Task<PagedResponse<AuditLogResponse>> ListAsync(
        string? action,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(action))
        {
            query = query.Where(log => log.Action == action);
        }

        if (from is not null)
        {
            query = query.Where(log => log.CreatedAt >= from);
        }

        if (to is not null)
        {
            query = query.Where(log => log.CreatedAt < to);
        }

        var total = await query.CountAsync(cancellationToken);
        var logs = await query
            .OrderByDescending(log => log.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<AuditLogResponse>(
            logs.Select(AuditLogResponse.From).ToList(),
            page,
            pageSize,
            total);
    }
}
