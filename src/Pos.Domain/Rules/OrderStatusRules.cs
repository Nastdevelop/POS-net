using Pos.Domain.Enums;

namespace Pos.Domain.Rules;

public static class OrderStatusRules
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> Allowed = new()
    {
        [OrderStatus.Pending] = [OrderStatus.Cancelled],
        [OrderStatus.Cooking] = [OrderStatus.Ready, OrderStatus.Cancelled],
        [OrderStatus.Ready] = [OrderStatus.Completed],
        [OrderStatus.Completed] = [],
        [OrderStatus.Cancelled] = [],
    };

    public static bool CanTransition(OrderStatus from, OrderStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public static bool IsCashierTransition(OrderStatus from, OrderStatus to) =>
        (from == OrderStatus.Cooking && to == OrderStatus.Ready) ||
        (from == OrderStatus.Ready && to == OrderStatus.Completed);

    public static bool RequiresPaidPayment(OrderStatus status) => status == OrderStatus.Cooking;
}
