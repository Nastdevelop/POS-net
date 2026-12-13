using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Entities;
using Pos.Domain.Enums;
using Pos.Domain.Rules;

namespace Pos.Application.Services;

public sealed class OrderService(IPosDbContext db, AuditService audit, IPosRealtimeNotifier realtime)
{
    public async Task<CreatePublicOrderResponse> CreatePublicAsync(
        CreatePublicOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.QrToken))
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["qrToken"] = ["QR token is required."],
            });
        }

        var table = await db.DiningTables.SingleOrDefaultAsync(
            candidate => candidate.QrToken == request.QrToken && candidate.IsActive,
            cancellationToken) ?? throw PosException.NotFound("Table not found or inactive.");

        var items = await BuildItemsAsync(request.Items, cancellationToken);
        var now = DateTime.UtcNow;
        var subtotal = items.Sum(item => item.LineTotal);

        var accessToken = SecureTokens.NewToken();
        var order = new Order
        {
            OrderNumber = DocumentNumbers.NewOrderNumber(),
            OrderType = OrderType.DineIn,
            TableId = table.Id,
            Table = table,
            Source = OrderSource.QrCustomer,
            CustomerAccessTokenHash = SecureTokens.Hash(accessToken),
            OrderStatus = OrderStatus.Pending,
            Subtotal = subtotal,
            DiscountTotal = 0,
            GrandTotal = subtotal,
            CreatedAt = now,
            UpdatedAt = now,
            Items = items,
        };

        db.Orders.Add(order);
        audit.Log(null, "order.created", nameof(Order), order.Id, $"QR order '{order.OrderNumber}' created for table '{table.TableNumber}'.");
        await db.SaveChangesAsync(cancellationToken);

        await realtime.OrderCreatedAsync(OrderNotification.From(order), cancellationToken);

        return new CreatePublicOrderResponse(OrderResponse.From(order), accessToken);
    }

    public async Task<OrderResponse> CreateCashierAsync(
        Guid userId,
        CreateCashierOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.OrderType == OrderType.DineIn && request.TableId is null)
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["tableId"] = ["Table is required for dine-in orders."],
            });
        }

        if (request.DiscountTotal < 0)
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["discountTotal"] = ["Discount cannot be negative."],
            });
        }

        DiningTable? table = null;
        if (request.TableId is not null)
        {
            table = await db.DiningTables.SingleOrDefaultAsync(
                candidate => candidate.Id == request.TableId && candidate.IsActive,
                cancellationToken) ?? throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["tableId"] = ["Table not found or inactive."],
            });
        }

        var items = await BuildItemsAsync(request.Items, cancellationToken);
        var subtotal = items.Sum(item => item.LineTotal);
        if (request.DiscountTotal > subtotal)
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["discountTotal"] = ["Discount cannot exceed the subtotal."],
            });
        }

        var now = DateTime.UtcNow;
        var order = new Order
        {
            OrderNumber = DocumentNumbers.NewOrderNumber(),
            OrderType = request.OrderType,
            TableId = table?.Id,
            Table = table,
            Source = OrderSource.CashierManual,
            OrderStatus = OrderStatus.Pending,
            Subtotal = subtotal,
            DiscountTotal = request.DiscountTotal,
            GrandTotal = subtotal - request.DiscountTotal,
            CreatedByUserId = userId,
            CreatedAt = now,
            UpdatedAt = now,
            Items = items,
        };

        db.Orders.Add(order);
        audit.Log(userId, "order.created", nameof(Order), order.Id, $"Manual order '{order.OrderNumber}' created.");
        await db.SaveChangesAsync(cancellationToken);

        await realtime.OrderCreatedAsync(OrderNotification.From(order), cancellationToken);

        return OrderResponse.From(order);
    }

    public async Task<OrderResponse> GetPublicAsync(
        Guid orderId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        var order = await QueryWithDetails()
            .SingleOrDefaultAsync(candidate => candidate.Id == orderId, cancellationToken)
            ?? throw PosException.NotFound("Order not found.");

        if (string.IsNullOrWhiteSpace(accessToken) || !SecureTokens.Matches(accessToken, order.CustomerAccessTokenHash))
        {
            throw PosException.Unauthorized("A valid order access token is required.");
        }

        return OrderResponse.From(order);
    }

    public async Task<OrderResponse> GetAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await QueryWithDetails()
            .SingleOrDefaultAsync(candidate => candidate.Id == orderId, cancellationToken)
            ?? throw PosException.NotFound("Order not found.");

        return OrderResponse.From(order);
    }

    public async Task<PagedResponse<OrderResponse>> ListAsync(
        OrderStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = QueryWithDetails();
        if (status is not null)
        {
            query = query.Where(order => order.OrderStatus == status);
        }

        var total = await query.CountAsync(cancellationToken);
        var orders = await query
            .OrderByDescending(order => order.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<OrderResponse>(
            orders.Select(OrderResponse.From).ToList(),
            page,
            pageSize,
            total);
    }

    public async Task<OrderResponse> UpdateStatusAsync(
        Guid userId,
        Guid orderId,
        UpdateOrderStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var order = await QueryWithDetails()
            .SingleOrDefaultAsync(candidate => candidate.Id == orderId, cancellationToken)
            ?? throw PosException.NotFound("Order not found.");

        if (!OrderStatusRules.CanTransition(order.OrderStatus, request.Status))
        {
            throw PosException.Conflict($"Cannot change order status from {order.OrderStatus} to {request.Status}.");
        }

        if (request.Status == OrderStatus.Cooking)
        {
            throw PosException.Conflict("Order moves to Cooking only after payment is confirmed.");
        }

        if (request.Status == OrderStatus.Cancelled &&
            order.Payments.Any(payment => payment.PaymentStatus == PaymentStatus.Paid))
        {
            throw PosException.Conflict("Paid orders cannot be cancelled without a refund flow.");
        }

        var from = order.OrderStatus;
        order.OrderStatus = request.Status;
        order.UpdatedAt = DateTime.UtcNow;

        db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = from,
            ToStatus = request.Status,
            ChangedByUserId = userId,
            Note = request.Note?.Trim(),
            CreatedAt = DateTime.UtcNow,
        });

        audit.Log(
            userId,
            "order.status_changed",
            nameof(Order),
            order.Id,
            $"Order '{order.OrderNumber}' changed from {from} to {request.Status}.",
            new { from = from.ToString(), to = request.Status.ToString() });

        await db.SaveChangesAsync(cancellationToken);
        await realtime.OrderUpdatedAsync(OrderNotification.From(order), cancellationToken);

        return OrderResponse.From(order);
    }

    private IQueryable<Order> QueryWithDetails() =>
        db.Orders
            .Include(order => order.Table)
            .Include(order => order.Items)
            .Include(order => order.Payments)
            .ThenInclude(payment => payment.Receipt);

    private async Task<List<OrderItem>> BuildItemsAsync(
        IReadOnlyList<OrderItemRequest>? requestedItems,
        CancellationToken cancellationToken)
    {
        if (requestedItems is null || requestedItems.Count == 0)
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["items"] = ["At least one order item is required."],
            });
        }

        var errors = new Dictionary<string, string[]>();
        var merged = requestedItems
            .GroupBy(item => new { item.MenuId, Notes = item.Notes?.Trim() })
            .Select(group => new OrderItemRequest(group.Key.MenuId, group.Sum(item => item.Quantity), group.Key.Notes))
            .ToList();

        if (merged.Any(item => item.Quantity <= 0))
        {
            errors["items"] = ["Item quantity must be greater than zero."];
        }

        if (merged.Any(item => item.MenuId == Guid.Empty))
        {
            errors["items"] = ["A valid menu id is required for every item."];
        }

        if (errors.Count > 0)
        {
            throw PosException.Validation(errors);
        }

        var menuIds = merged.Select(item => item.MenuId).Distinct().ToList();
        var menus = await db.Menus
            .Include(menu => menu.Category)
            .Where(menu => menuIds.Contains(menu.Id))
            .ToListAsync(cancellationToken);

        if (menus.Count != menuIds.Count)
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["items"] = ["One or more menus do not exist."],
            });
        }

        var unavailable = menus.FirstOrDefault(menu => !menu.IsAvailable || menu.Category is null || !menu.Category.IsActive);
        if (unavailable is not null)
        {
            throw PosException.Conflict($"Menu '{unavailable.Name}' is not available.");
        }

        var now = DateTime.UtcNow;
        return merged.Select(item =>
        {
            var menu = menus.Single(candidate => candidate.Id == item.MenuId);
            var lineTotal = Math.Round(menu.Price * item.Quantity, 2, MidpointRounding.AwayFromZero);

            return new OrderItem
            {
                MenuId = menu.Id,
                Menu = menu,
                MenuNameSnapshot = menu.Name,
                UnitPriceSnapshot = menu.Price,
                Quantity = item.Quantity,
                LineTotal = lineTotal,
                Notes = item.Notes,
                CreatedAt = now,
            };
        }).ToList();
    }
}
