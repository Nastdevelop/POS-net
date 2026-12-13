using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Entities;

namespace Pos.Application.Services;

public sealed class ReceiptService(IPosDbContext db, AuditService audit, ReceiptOptions options)
{
    public async Task<ReceiptDetailResponse> GetPublicAsync(
        Guid orderId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        var order = await db.Orders.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == orderId, cancellationToken)
            ?? throw PosException.NotFound("Order not found.");

        if (string.IsNullOrWhiteSpace(accessToken) || !SecureTokens.Matches(accessToken, order.CustomerAccessTokenHash))
        {
            throw PosException.Unauthorized("A valid order access token is required.");
        }

        return await GetReceiptAsync(orderId, cancellationToken);
    }

    public Task<ReceiptDetailResponse> GetForCashierAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        GetReceiptAsync(orderId, cancellationToken);

    public async Task<ReceiptDetailResponse> ReprintAsync(
        Guid userId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var receipt = await QueryDetails()
            .SingleOrDefaultAsync(candidate => candidate.OrderId == orderId, cancellationToken)
            ?? throw PosException.NotFound("Receipt not found.");

        audit.Log(
            userId,
            "receipt.reprinted",
            nameof(Receipt),
            receipt.Id,
            $"Receipt '{receipt.ReceiptNumber}' reprinted.");

        await db.SaveChangesAsync(cancellationToken);

        return ReceiptDetailResponse.From(receipt, options.BusinessName);
    }

    private async Task<ReceiptDetailResponse> GetReceiptAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var receipt = await QueryDetails()
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.OrderId == orderId, cancellationToken)
            ?? throw PosException.NotFound("Receipt not found.");

        return ReceiptDetailResponse.From(receipt, options.BusinessName);
    }

    private IQueryable<Receipt> QueryDetails() =>
        db.Receipts
            .Include(receipt => receipt.Order!).ThenInclude(order => order.Items)
            .Include(receipt => receipt.Order!).ThenInclude(order => order.Table)
            .Include(receipt => receipt.Payment);
}
