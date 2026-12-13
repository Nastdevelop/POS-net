using Pos.Domain.Entities;
using Pos.Domain.Enums;

namespace Pos.Application.Common;

public interface IPosRealtimeNotifier
{
    Task OrderCreatedAsync(OrderNotification notification, CancellationToken cancellationToken = default);

    Task OrderUpdatedAsync(OrderNotification notification, CancellationToken cancellationToken = default);
}

public record OrderNotification(
    Guid OrderId,
    string OrderNumber,
    OrderStatus Status,
    OrderType OrderType,
    string? TableNumber,
    decimal GrandTotal,
    DateTime UpdatedAt)
{
    public static OrderNotification From(Order order) => new(
        order.Id,
        order.OrderNumber,
        order.OrderStatus,
        order.OrderType,
        order.Table?.TableNumber,
        order.GrandTotal,
        order.UpdatedAt);
}
