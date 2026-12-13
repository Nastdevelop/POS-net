using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Entities;

namespace Pos.Application.Services;

public sealed class CashTransactionService(IPosDbContext db, AuditService audit)
{
    public async Task<CashTransactionResponse> CreateAsync(
        Guid userId,
        CashTransactionRequest request,
        CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.Amount <= 0)
        {
            errors["amount"] = ["Amount must be greater than zero."];
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            errors["description"] = ["Description is required."];
        }

        if (errors.Count > 0)
        {
            throw PosException.Validation(errors);
        }

        var now = DateTime.UtcNow;
        var transaction = new CashTransaction
        {
            Type = request.Type,
            Amount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
            Description = request.Description!.Trim(),
            CreatedByUserId = userId,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.CashTransactions.Add(transaction);
        audit.Log(
            userId,
            "cash.created",
            nameof(CashTransaction),
            transaction.Id,
            $"Cash {transaction.Type} of {transaction.Amount} recorded.");

        await db.SaveChangesAsync(cancellationToken);

        return CashTransactionResponse.From(transaction);
    }

    public async Task<PagedResponse<CashTransactionResponse>> ListAsync(
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.CashTransactions.AsNoTracking();
        if (from is not null)
        {
            query = query.Where(transaction => transaction.CreatedAt >= from);
        }

        if (to is not null)
        {
            query = query.Where(transaction => transaction.CreatedAt < to);
        }

        var total = await query.CountAsync(cancellationToken);
        var transactions = await query
            .OrderByDescending(transaction => transaction.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<CashTransactionResponse>(
            transactions.Select(CashTransactionResponse.From).ToList(),
            page,
            pageSize,
            total);
    }

    public async Task VoidAsync(
        Guid userId,
        Guid id,
        VoidCashTransactionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["reason"] = ["Void reason is required."],
            });
        }

        var transaction = await db.CashTransactions
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            ?? throw PosException.NotFound("Cash transaction not found.");

        if (transaction.VoidedAt is not null)
        {
            throw PosException.Conflict("Cash transaction is already voided.");
        }

        var now = DateTime.UtcNow;
        transaction.VoidedAt = now;
        transaction.VoidedByUserId = userId;
        transaction.VoidReason = request.Reason.Trim();
        transaction.UpdatedAt = now;

        audit.Log(
            userId,
            "cash.voided",
            nameof(CashTransaction),
            transaction.Id,
            $"Cash transaction voided: {transaction.VoidReason}");

        await db.SaveChangesAsync(cancellationToken);
    }
}
