using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Enums;

namespace Pos.Application.Services;

public sealed class ReportService(IPosDbContext db)
{
    public async Task<SalesReportResponse> SalesAsync(
        DateTime? from,
        DateTime? to,
        CancellationToken cancellationToken = default)
    {
        var (start, end) = Normalize(from, to);

        var payments = await db.Payments.AsNoTracking()
            .Where(payment =>
                payment.PaymentStatus == PaymentStatus.Paid &&
                payment.PaidAt != null &&
                payment.PaidAt >= start &&
                payment.PaidAt < end)
            .Select(payment => new
            {
                payment.Amount,
                payment.Method,
                PaidAt = payment.PaidAt!.Value,
                payment.OrderId,
            })
            .ToListAsync(cancellationToken);

        var byMethod = payments
            .GroupBy(payment => payment.Method)
            .Select(group => new SalesByMethodResponse(group.Key, group.Count(), group.Sum(item => item.Amount)))
            .OrderBy(item => item.Method)
            .ToList();

        var byDay = payments
            .GroupBy(payment => payment.PaidAt.Date)
            .Select(group => new SalesByDayResponse(
                group.Key,
                group.Select(item => item.OrderId).Distinct().Count(),
                group.Sum(item => item.Amount)))
            .OrderBy(item => item.Date)
            .ToList();

        return new SalesReportResponse(
            start,
            end,
            payments.Select(payment => payment.OrderId).Distinct().Count(),
            payments.Sum(payment => payment.Amount),
            byMethod,
            byDay);
    }

    public async Task<CashReportResponse> CashAsync(
        DateTime? from,
        DateTime? to,
        CancellationToken cancellationToken = default)
    {
        var (start, end) = Normalize(from, to);

        var transactions = await db.CashTransactions.AsNoTracking()
            .Where(transaction =>
                transaction.VoidedAt == null &&
                transaction.CreatedAt >= start &&
                transaction.CreatedAt < end)
            .Select(transaction => new { transaction.Type, transaction.Amount })
            .ToListAsync(cancellationToken);

        var income = transactions
            .Where(transaction => transaction.Type == CashTransactionType.Income)
            .Sum(transaction => transaction.Amount);

        var expense = transactions
            .Where(transaction => transaction.Type == CashTransactionType.Expense)
            .Sum(transaction => transaction.Amount);

        return new CashReportResponse(start, end, income, expense, income - expense);
    }

    private static (DateTime Start, DateTime End) Normalize(DateTime? from, DateTime? to)
    {
        var end = to?.ToUniversalTime() ?? DateTime.UtcNow;
        var start = from?.ToUniversalTime() ?? end.Date.AddDays(-30);

        if (end <= start)
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["to"] = ["The end date must be after the start date."],
            });
        }

        return (start, end);
    }
}
