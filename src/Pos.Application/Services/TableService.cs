using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Entities;

namespace Pos.Application.Services;

public sealed class TableService(IPosDbContext db, AuditService audit)
{
    public async Task<IReadOnlyList<TableResponse>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default)
    {
        var query = db.DiningTables.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(table => table.IsActive);
        }

        var tables = await query.OrderBy(table => table.TableNumber).ToListAsync(cancellationToken);
        return tables.Select(TableResponse.From).ToList();
    }

    public async Task<TableResponse> CreateAsync(Guid actorId, TableRequest request, CancellationToken cancellationToken = default)
    {
        var tableNumber = Validate(request);
        await EnsureUniqueAsync(tableNumber, null, cancellationToken);

        var now = DateTime.UtcNow;
        var table = new DiningTable
        {
            TableNumber = tableNumber,
            QrToken = SecureTokens.NewToken(),
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.DiningTables.Add(table);
        audit.Log(actorId, "table.created", nameof(DiningTable), table.Id, $"Table '{table.TableNumber}' created.");
        await db.SaveChangesAsync(cancellationToken);

        return TableResponse.From(table);
    }

    public async Task<TableResponse> UpdateAsync(Guid actorId, Guid id, TableRequest request, CancellationToken cancellationToken = default)
    {
        var tableNumber = Validate(request);
        var table = await db.DiningTables.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            ?? throw PosException.NotFound("Table not found.");

        await EnsureUniqueAsync(tableNumber, id, cancellationToken);

        table.TableNumber = tableNumber;
        table.IsActive = request.IsActive;
        table.UpdatedAt = DateTime.UtcNow;

        audit.Log(actorId, "table.updated", nameof(DiningTable), table.Id, $"Table '{table.TableNumber}' updated.");
        await db.SaveChangesAsync(cancellationToken);

        return TableResponse.From(table);
    }

    public async Task<TableResponse> RegenerateQrAsync(Guid actorId, Guid id, CancellationToken cancellationToken = default)
    {
        var table = await db.DiningTables.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            ?? throw PosException.NotFound("Table not found.");

        table.QrToken = SecureTokens.NewToken();
        table.UpdatedAt = DateTime.UtcNow;

        audit.Log(actorId, "table.qr_regenerated", nameof(DiningTable), table.Id, $"QR token regenerated for table '{table.TableNumber}'.");
        await db.SaveChangesAsync(cancellationToken);

        return TableResponse.From(table);
    }

    public async Task<PublicTableResponse> ResolvePublicTableAsync(string qrToken, CancellationToken cancellationToken = default)
    {
        var table = await db.DiningTables.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.QrToken == qrToken && candidate.IsActive, cancellationToken)
            ?? throw PosException.NotFound("Table not found or inactive.");

        return new PublicTableResponse(table.Id, table.TableNumber);
    }

    public async Task DeactivateAsync(Guid actorId, Guid id, CancellationToken cancellationToken = default)
    {
        var table = await db.DiningTables.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            ?? throw PosException.NotFound("Table not found.");

        table.IsActive = false;
        table.UpdatedAt = DateTime.UtcNow;

        audit.Log(actorId, "table.deactivated", nameof(DiningTable), table.Id, $"Table '{table.TableNumber}' deactivated.");
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureUniqueAsync(string tableNumber, Guid? exceptId, CancellationToken cancellationToken)
    {
        var exists = await db.DiningTables.AnyAsync(
            table => table.TableNumber == tableNumber && (exceptId == null || table.Id != exceptId),
            cancellationToken);

        if (exists)
        {
            throw PosException.Conflict($"Table number '{tableNumber}' already exists.");
        }
    }

    private static string Validate(TableRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TableNumber))
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["tableNumber"] = ["Table number is required."],
            });
        }

        return request.TableNumber.Trim();
    }
}
