using Pos.Domain.Entities;
using Pos.Domain.Enums;

namespace Pos.Application.Contracts;

public record CashTransactionRequest(CashTransactionType Type, decimal Amount, string? Description);

public record VoidCashTransactionRequest(string? Reason);

public record CashTransactionResponse(
    Guid Id,
    CashTransactionType Type,
    decimal Amount,
    string Description,
    Guid CreatedByUserId,
    DateTime CreatedAt,
    DateTime? VoidedAt,
    string? VoidReason)
{
    public static CashTransactionResponse From(CashTransaction transaction) => new(
        transaction.Id,
        transaction.Type,
        transaction.Amount,
        transaction.Description,
        transaction.CreatedByUserId,
        transaction.CreatedAt,
        transaction.VoidedAt,
        transaction.VoidReason);
}

public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public record SalesByMethodResponse(PaymentMethod Method, int Count, decimal Amount);

public record SalesByDayResponse(DateTime Date, int Orders, decimal Amount);

public record SalesReportResponse(
    DateTime From,
    DateTime To,
    int PaidOrders,
    decimal GrossSales,
    IReadOnlyList<SalesByMethodResponse> ByMethod,
    IReadOnlyList<SalesByDayResponse> ByDay);

public record CashReportResponse(
    DateTime From,
    DateTime To,
    decimal Income,
    decimal Expense,
    decimal Net);

public record AuditLogResponse(
    Guid Id,
    Guid? ActorUserId,
    string Action,
    string EntityType,
    string EntityId,
    string? Description,
    string? CorrelationId,
    DateTime CreatedAt)
{
    public static AuditLogResponse From(AuditLog log) => new(
        log.Id,
        log.ActorUserId,
        log.Action,
        log.EntityType,
        log.EntityId,
        log.Description,
        log.CorrelationId,
        log.CreatedAt);
}
