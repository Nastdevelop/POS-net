using System.Security.Claims;
using Pos.Application.Contracts;
using Pos.Application.Services;
using Pos.Domain.Enums;

namespace Pos.Api.Endpoints;

public static class CashierEndpoints
{
    public static IEndpointRouteBuilder MapCashierEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/cashier")
            .WithTags("Cashier")
            .RequireAuthorization(policy => policy.RequireRole("Cashier"));

        group.MapGet("/orders", async (
                OrderStatus? status,
                int page,
                int pageSize,
                OrderService orders,
                CancellationToken cancellationToken) =>
            {
                page = page == 0 ? 1 : page;
                pageSize = pageSize == 0 ? 20 : pageSize;
                return Results.Ok(await orders.ListAsync(status, page, pageSize, cancellationToken));
            })
            .WithName("ListCashierOrders");

        group.MapGet("/orders/{orderId:guid}", async (
                Guid orderId,
                OrderService orders,
                CancellationToken cancellationToken) =>
                Results.Ok(await orders.GetAsync(orderId, cancellationToken)))
            .WithName("GetCashierOrder");

        group.MapPost("/orders", async (
                ClaimsPrincipal principal,
                CreateCashierOrderRequest request,
                OrderService orders,
                PaymentService payments,
                CancellationToken cancellationToken) =>
            {
                var userId = principal.GetUserId();
                var created = await orders.CreateCashierAsync(userId, request, cancellationToken);
                var payment = await payments.CreateForOrderAsync(created.Id, request.PaymentMethod, userId, cancellationToken);
                var order = await orders.GetAsync(created.Id, cancellationToken);

                return Results.Created(
                    $"/api/v1/cashier/orders/{created.Id}",
                    new { order, redirectUrl = payment.RedirectUrl });
            })
            .WithName("CreateCashierOrder")
            .WithSummary("Create a manual Dine-in or Takeaway order and its pending payment.");

        group.MapPost("/orders/{orderId:guid}/confirm-cash", async (
                Guid orderId,
                ClaimsPrincipal principal,
                PaymentService payments,
                CancellationToken cancellationToken) =>
                Results.Ok(await payments.ConfirmCashAsync(principal.GetUserId(), orderId, cancellationToken)))
            .WithName("ConfirmCashPayment")
            .WithSummary("Confirm cash received. This pays the order, moves it to Cooking, and issues the receipt.");

        group.MapPatch("/orders/{orderId:guid}/status", async (
                Guid orderId,
                UpdateOrderStatusRequest request,
                ClaimsPrincipal principal,
                OrderService orders,
                CancellationToken cancellationToken) =>
                Results.Ok(await orders.UpdateStatusAsync(principal.GetUserId(), orderId, request, cancellationToken)))
            .WithName("UpdateOrderStatus")
            .WithSummary("Move an order Cooking -> Ready -> Completed, or cancel an unpaid order.");

        group.MapGet("/orders/{orderId:guid}/receipt", async (
                Guid orderId,
                ReceiptService receipts,
                CancellationToken cancellationToken) =>
                Results.Ok(await receipts.GetForCashierAsync(orderId, cancellationToken)))
            .WithName("GetCashierReceipt");

        group.MapPost("/orders/{orderId:guid}/receipt/reprint", async (
                Guid orderId,
                ClaimsPrincipal principal,
                ReceiptService receipts,
                CancellationToken cancellationToken) =>
                Results.Ok(await receipts.ReprintAsync(principal.GetUserId(), orderId, cancellationToken)))
            .WithName("ReprintReceipt")
            .WithSummary("Fetch a receipt for printing and record the reprint in the audit log.");

        group.MapPost("/cash-transactions", async (
                CashTransactionRequest request,
                ClaimsPrincipal principal,
                CashTransactionService cashTransactions,
                CancellationToken cancellationToken) =>
            {
                var created = await cashTransactions.CreateAsync(principal.GetUserId(), request, cancellationToken);
                return Results.Created($"/api/v1/cashier/cash-transactions/{created.Id}", created);
            })
            .WithName("CreateCashTransaction")
            .WithSummary("Record cash income or expense with a mandatory description.");

        group.MapGet("/cash-transactions", async (
                DateTime? from,
                DateTime? to,
                int page,
                int pageSize,
                CashTransactionService cashTransactions,
                CancellationToken cancellationToken) =>
            {
                page = page == 0 ? 1 : page;
                pageSize = pageSize == 0 ? 20 : pageSize;
                return Results.Ok(await cashTransactions.ListAsync(from, to, page, pageSize, cancellationToken));
            })
            .WithName("ListCashTransactions");

        // The technical design lists both /cashier/transactions and /cashier/cash-transactions.
        group.MapGet("/transactions", async (
                DateTime? from,
                DateTime? to,
                int page,
                int pageSize,
                CashTransactionService cashTransactions,
                CancellationToken cancellationToken) =>
            {
                page = page == 0 ? 1 : page;
                pageSize = pageSize == 0 ? 20 : pageSize;
                return Results.Ok(await cashTransactions.ListAsync(from, to, page, pageSize, cancellationToken));
            })
            .WithName("ListCashierTransactions")
            .WithSummary("Alias of /cashier/cash-transactions.");

        group.MapPost("/cash-transactions/{id:guid}/void", async (
                Guid id,
                VoidCashTransactionRequest request,
                ClaimsPrincipal principal,
                CashTransactionService cashTransactions,
                CancellationToken cancellationToken) =>
            {
                await cashTransactions.VoidAsync(principal.GetUserId(), id, request, cancellationToken);
                return Results.NoContent();
            })
            .WithName("VoidCashTransaction")
            .WithSummary("Void a cash entry without deleting history. A reason is required.");

        return app;
    }
}
