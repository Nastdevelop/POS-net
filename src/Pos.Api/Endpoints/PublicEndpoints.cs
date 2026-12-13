using Pos.Application.Contracts;
using Pos.Application.Services;

namespace Pos.Api.Endpoints;

public static class PublicEndpoints
{
    public static IEndpointRouteBuilder MapPublicEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/public").WithTags("Public");

        group.MapGet("/tables/{qrToken}", async (string qrToken, TableService tables, CancellationToken cancellationToken) =>
                Results.Ok(await tables.ResolvePublicTableAsync(qrToken, cancellationToken)))
            .AllowAnonymous()
            .WithName("ResolvePublicTable")
            .WithSummary("Validate a table QR token and return its table number.");

        group.MapGet("/categories", async (CategoryService categories, CancellationToken cancellationToken) =>
                Results.Ok(await categories.ListAsync(false, cancellationToken)))
            .AllowAnonymous()
            .WithName("ListPublicCategories");

        group.MapGet("/menus", async (MenuService menus, CancellationToken cancellationToken) =>
                Results.Ok(await menus.ListAsync(false, cancellationToken)))
            .AllowAnonymous()
            .WithName("ListPublicMenus");

        group.MapPost("/orders", async (CreatePublicOrderRequest request, OrderService orders, CancellationToken cancellationToken) =>
            {
                var created = await orders.CreatePublicAsync(request, cancellationToken);
                return Results.Created($"/api/v1/public/orders/{created.Order.Id}", created);
            })
            .AllowAnonymous()
            .WithName("CreatePublicOrder")
            .WithSummary("Create a QR dine-in order. The returned access token is required for later customer calls.");

        group.MapGet("/orders/{orderId:guid}", async (
                Guid orderId,
                HttpRequest httpRequest,
                OrderService orders,
                CancellationToken cancellationToken) =>
                Results.Ok(await orders.GetPublicAsync(orderId, httpRequest.GetOrderAccessToken(), cancellationToken)))
            .AllowAnonymous()
            .WithName("GetPublicOrder")
            .WithSummary("Get an order and payment status using the X-Order-Token header.");

        group.MapPost("/orders/{orderId:guid}/payments", async (
                Guid orderId,
                CreatePaymentRequest request,
                HttpRequest httpRequest,
                OrderService orders,
                PaymentService payments,
                CancellationToken cancellationToken) =>
            {
                // Verify the customer owns this order before creating a payment.
                await orders.GetPublicAsync(orderId, httpRequest.GetOrderAccessToken(), cancellationToken);
                return Results.Ok(await payments.CreateForOrderAsync(orderId, request.Method, null, cancellationToken));
            })
            .AllowAnonymous()
            .WithName("CreatePublicPayment")
            .WithSummary("Choose Cash or Payment Gateway for a QR order.");

        group.MapGet("/orders/{orderId:guid}/receipt", async (
                Guid orderId,
                HttpRequest httpRequest,
                ReceiptService receipts,
                CancellationToken cancellationToken) =>
                Results.Ok(await receipts.GetPublicAsync(orderId, httpRequest.GetOrderAccessToken(), cancellationToken)))
            .AllowAnonymous()
            .WithName("GetPublicReceipt")
            .WithSummary("Get the receipt after payment is confirmed.");

        return app;
    }
}
