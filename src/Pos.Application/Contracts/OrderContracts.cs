using Pos.Domain.Entities;
using Pos.Domain.Enums;

namespace Pos.Application.Contracts;

public record OrderItemRequest(Guid MenuId, int Quantity, string? Notes);

public record CreatePublicOrderRequest(string? QrToken, IReadOnlyList<OrderItemRequest>? Items);

public record CreateCashierOrderRequest(
    OrderType OrderType,
    Guid? TableId,
    PaymentMethod PaymentMethod,
    IReadOnlyList<OrderItemRequest>? Items,
    decimal DiscountTotal = 0);

public record UpdateOrderStatusRequest(OrderStatus Status, string? Note);

public record CreatePaymentRequest(PaymentMethod Method);

public record OrderItemResponse(
    Guid Id,
    Guid? MenuId,
    string Name,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal,
    string? Notes)
{
    public static OrderItemResponse From(OrderItem item) => new(
        item.Id,
        item.MenuId,
        item.MenuNameSnapshot,
        item.UnitPriceSnapshot,
        item.Quantity,
        item.LineTotal,
        item.Notes);
}

public record PaymentResponse(
    Guid Id,
    PaymentMethod Method,
    string? Provider,
    string? ProviderReference,
    decimal Amount,
    PaymentStatus Status,
    DateTime? PaidAt,
    DateTime CreatedAt)
{
    public static PaymentResponse From(Payment payment) => new(
        payment.Id,
        payment.Method,
        payment.Provider,
        payment.ProviderReference,
        payment.Amount,
        payment.PaymentStatus,
        payment.PaidAt,
        payment.CreatedAt);
}

public record ReceiptResponse(
    Guid Id,
    string ReceiptNumber,
    Guid OrderId,
    Guid PaymentId,
    DateTime IssuedAt)
{
    public static ReceiptResponse From(Receipt receipt) => new(
        receipt.Id,
        receipt.ReceiptNumber,
        receipt.OrderId,
        receipt.PaymentId,
        receipt.IssuedAt);
}

public record ReceiptItemResponse(string Name, decimal UnitPrice, int Quantity, decimal LineTotal, string? Notes);

public record ReceiptDetailResponse(
    Guid Id,
    string ReceiptNumber,
    string BusinessName,
    string OrderNumber,
    DateTime IssuedAt,
    OrderType OrderType,
    string? TableNumber,
    OrderStatus OrderStatus,
    PaymentMethod PaymentMethod,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal GrandTotal,
    IReadOnlyList<ReceiptItemResponse> Items)
{
    public static ReceiptDetailResponse From(Receipt receipt, string businessName)
    {
        var order = receipt.Order ?? throw new InvalidOperationException("Receipt order was not loaded.");
        var payment = receipt.Payment ?? throw new InvalidOperationException("Receipt payment was not loaded.");

        return new ReceiptDetailResponse(
            receipt.Id,
            receipt.ReceiptNumber,
            businessName,
            order.OrderNumber,
            receipt.IssuedAt,
            order.OrderType,
            order.Table?.TableNumber,
            order.OrderStatus,
            payment.Method,
            order.Subtotal,
            order.DiscountTotal,
            order.GrandTotal,
            order.Items
                .OrderBy(item => item.CreatedAt)
                .Select(item => new ReceiptItemResponse(
                    item.MenuNameSnapshot,
                    item.UnitPriceSnapshot,
                    item.Quantity,
                    item.LineTotal,
                    item.Notes))
                .ToList());
    }
}

public record OrderResponse(
    Guid Id,
    string OrderNumber,
    OrderType OrderType,
    OrderSource Source,
    Guid? TableId,
    string? TableNumber,
    OrderStatus Status,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal GrandTotal,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<OrderItemResponse> Items,
    IReadOnlyList<PaymentResponse> Payments,
    ReceiptResponse? Receipt)
{
    public static OrderResponse From(Order order) => new(
        order.Id,
        order.OrderNumber,
        order.OrderType,
        order.Source,
        order.TableId,
        order.Table?.TableNumber,
        order.OrderStatus,
        order.Subtotal,
        order.DiscountTotal,
        order.GrandTotal,
        order.CreatedAt,
        order.UpdatedAt,
        order.Items.OrderBy(item => item.CreatedAt).Select(OrderItemResponse.From).ToList(),
        order.Payments.OrderBy(payment => payment.CreatedAt).Select(PaymentResponse.From).ToList(),
        order.Payments
            .Select(payment => payment.Receipt)
            .Where(receipt => receipt is not null)
            .Select(receipt => ReceiptResponse.From(receipt!))
            .FirstOrDefault());
}

public record CreatePublicOrderResponse(OrderResponse Order, string AccessToken);

public record PaymentWebhookPayload(
    string? EventId,
    string? ProviderReference,
    decimal Amount,
    string? Currency,
    string? Status,
    string? OrderNumber);
