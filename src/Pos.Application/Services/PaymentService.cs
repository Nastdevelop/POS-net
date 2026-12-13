using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Entities;
using Pos.Domain.Enums;

namespace Pos.Application.Services;

public sealed class PaymentService(
    IPosDbContext db,
    IPaymentGateway paymentGateway,
    AuditService audit,
    IPosRealtimeNotifier realtime)
{
    public async Task<CreatePaymentResponse> CreateForOrderAsync(
        Guid orderId,
        PaymentMethod method,
        Guid? actorUserId,
        CancellationToken cancellationToken = default)
    {
        var order = await QueryWithDetails()
            .SingleOrDefaultAsync(candidate => candidate.Id == orderId, cancellationToken)
            ?? throw PosException.NotFound("Order not found.");

        if (order.OrderStatus != OrderStatus.Pending)
        {
            throw PosException.Conflict("Payment can only be created for pending orders.");
        }

        if (order.Payments.Any(payment => payment.PaymentStatus == PaymentStatus.Paid))
        {
            throw PosException.Conflict("Order is already paid.");
        }

        var existing = order.Payments.FirstOrDefault(payment => payment.PaymentStatus == PaymentStatus.Pending);
        if (existing is not null)
        {
            if (existing.Method != method)
            {
                throw PosException.Conflict("A pending payment with a different method already exists.");
            }

            return new CreatePaymentResponse(PaymentResponse.From(existing), null);
        }

        var payment = new Payment
        {
            OrderId = order.Id,
            Order = order,
            Method = method,
            Amount = order.GrandTotal,
            PaymentStatus = PaymentStatus.Pending,
        };

        string? redirectUrl = null;
        if (method == PaymentMethod.PaymentGateway)
        {
            var transaction = await paymentGateway.CreateTransactionAsync(order, payment, cancellationToken);
            payment.Provider = paymentGateway.Name;
            payment.ProviderReference = transaction.ProviderReference;
            redirectUrl = transaction.RedirectUrl;
        }

        db.Payments.Add(payment);
        audit.Log(
            actorUserId,
            "payment.created",
            nameof(Payment),
            payment.Id,
            $"Payment for order '{order.OrderNumber}' created with method {method}.");

        await db.SaveChangesAsync(cancellationToken);

        return new CreatePaymentResponse(PaymentResponse.From(payment), redirectUrl);
    }

    public async Task<OrderResponse> ConfirmCashAsync(
        Guid cashierUserId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var order = await QueryWithDetails()
            .SingleOrDefaultAsync(candidate => candidate.Id == orderId, cancellationToken)
            ?? throw PosException.NotFound("Order not found.");

        if (order.Payments.Any(payment => payment.PaymentStatus == PaymentStatus.Paid))
        {
            throw PosException.Conflict("Order is already paid.");
        }

        var payment = order.Payments
            .FirstOrDefault(candidate =>
                candidate.Method == PaymentMethod.Cash &&
                candidate.PaymentStatus == PaymentStatus.Pending)
            ?? throw PosException.Conflict("No pending cash payment found for this order.");

        var now = DateTime.UtcNow;
        payment.PaymentStatus = PaymentStatus.Paid;
        payment.PaidAt = now;
        payment.ConfirmedByUserId = cashierUserId;
        payment.UpdatedAt = now;

        var fromStatus = order.OrderStatus;
        order.OrderStatus = OrderStatus.Cooking;
        order.UpdatedAt = now;

        db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = fromStatus,
            ToStatus = OrderStatus.Cooking,
            ChangedByUserId = cashierUserId,
            Note = "Cash payment confirmed.",
            CreatedAt = now,
        });

        IssueReceipt(payment, order, now);

        audit.Log(
            cashierUserId,
            "payment.cash_confirmed",
            nameof(Order),
            order.Id,
            $"Cash payment confirmed for order '{order.OrderNumber}'.",
            new { amount = payment.Amount, paymentId = payment.Id });

        await db.SaveChangesAsync(cancellationToken);
        await realtime.OrderUpdatedAsync(OrderNotification.From(order), cancellationToken);

        return OrderResponse.From(order);
    }

    public async Task<WebhookResult> HandleWebhookAsync(
        string provider,
        string payload,
        string? signature,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(provider, paymentGateway.Name, StringComparison.OrdinalIgnoreCase))
        {
            throw PosException.NotFound("Unknown payment provider.");
        }

        if (!paymentGateway.VerifyWebhook(payload, signature))
        {
            throw PosException.Unauthorized("Invalid webhook signature.");
        }

        PaymentWebhookPayload? webhook;
        try
        {
            webhook = JsonSerializer.Deserialize<PaymentWebhookPayload>(
                payload,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException)
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["payload"] = ["Webhook payload is not valid JSON."],
            });
        }

        if (webhook is null ||
            string.IsNullOrWhiteSpace(webhook.EventId) ||
            string.IsNullOrWhiteSpace(webhook.ProviderReference))
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["payload"] = ["eventId and providerReference are required."],
            });
        }

        var existingEvent = await db.PaymentWebhookEvents
            .SingleOrDefaultAsync(
                candidate => candidate.Provider == provider && candidate.ProviderEventId == webhook.EventId,
                cancellationToken);

        if (existingEvent is not null)
        {
            return new WebhookResult("duplicate", true);
        }

        var webhookEvent = new PaymentWebhookEvent
        {
            Provider = provider,
            ProviderEventId = webhook.EventId,
            PayloadJson = payload,
            ReceivedAt = DateTime.UtcNow,
            ProcessingStatus = WebhookProcessingStatus.Received,
        };

        db.PaymentWebhookEvents.Add(webhookEvent);

        var payment = await db.Payments
            .Include(candidate => candidate.Order!).ThenInclude(order => order.Items)
            .Include(candidate => candidate.Order!).ThenInclude(order => order.Table)
            .Include(candidate => candidate.Receipt)
            .SingleOrDefaultAsync(
                candidate => candidate.ProviderReference == webhook.ProviderReference &&
                             candidate.Provider == paymentGateway.Name,
                cancellationToken);

        if (payment?.Order is null)
        {
            webhookEvent.ProcessingStatus = WebhookProcessingStatus.Failed;
            webhookEvent.ProcessedAt = DateTime.UtcNow;
            webhookEvent.ErrorMessage = "Payment reference not found.";
            await db.SaveChangesAsync(cancellationToken);
            throw PosException.NotFound("Payment reference not found.");
        }

        var currency = webhook.Currency ?? "IDR";
        if (!string.Equals(currency, "IDR", StringComparison.OrdinalIgnoreCase))
        {
            webhookEvent.ProcessingStatus = WebhookProcessingStatus.Ignored;
            webhookEvent.ProcessedAt = DateTime.UtcNow;
            webhookEvent.ErrorMessage = $"Unsupported currency '{currency}'.";
            await db.SaveChangesAsync(cancellationToken);
            return new WebhookResult("ignored", false);
        }

        if (webhook.Amount != payment.Amount)
        {
            webhookEvent.ProcessingStatus = WebhookProcessingStatus.Ignored;
            webhookEvent.ProcessedAt = DateTime.UtcNow;
            webhookEvent.ErrorMessage = $"Amount mismatch: expected {payment.Amount}, received {webhook.Amount}.";
            await db.SaveChangesAsync(cancellationToken);
            return new WebhookResult("ignored", false);
        }

        var status = webhook.Status?.Trim().ToLowerInvariant();
        var now = DateTime.UtcNow;
        var webhookOrder = payment.Order!;

        switch (status)
        {
            case "paid":
            case "settlement":
            case "success":
                if (payment.PaymentStatus == PaymentStatus.Paid)
                {
                    webhookEvent.ProcessingStatus = WebhookProcessingStatus.Ignored;
                    webhookEvent.ProcessedAt = now;
                    webhookEvent.ErrorMessage = "Payment was already paid.";
                    await db.SaveChangesAsync(cancellationToken);
                    return new WebhookResult("already-paid", true);
                }

                payment.PaymentStatus = PaymentStatus.Paid;
                payment.PaidAt = now;
                payment.UpdatedAt = now;

                var fromStatus = webhookOrder.OrderStatus;
                webhookOrder.OrderStatus = OrderStatus.Cooking;
                webhookOrder.UpdatedAt = now;

                db.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = webhookOrder.Id,
                    FromStatus = fromStatus,
                    ToStatus = OrderStatus.Cooking,
                    ChangedByUserId = null,
                    Note = $"Payment gateway '{paymentGateway.Name}' confirmed payment.",
                    CreatedAt = now,
                });

                IssueReceipt(payment, webhookOrder, now);
                break;

            case "failed":
            case "deny":
            case "cancelled":
            case "cancel":
                payment.PaymentStatus = PaymentStatus.Failed;
                payment.UpdatedAt = now;
                break;

            case "expired":
                payment.PaymentStatus = PaymentStatus.Expired;
                payment.UpdatedAt = now;
                break;

            default:
                webhookEvent.ProcessingStatus = WebhookProcessingStatus.Ignored;
                webhookEvent.ProcessedAt = now;
                webhookEvent.ErrorMessage = $"Unsupported payment status '{status}'.";
                await db.SaveChangesAsync(cancellationToken);
                return new WebhookResult("ignored", false);
        }

        webhookEvent.ProcessingStatus = WebhookProcessingStatus.Processed;
        webhookEvent.ProcessedAt = now;

        audit.Log(
            null,
            "payment.webhook_processed",
            nameof(Payment),
            payment.Id,
            $"Webhook '{webhook.EventId}' processed with status '{status}'.",
            new { provider, status });

        await db.SaveChangesAsync(cancellationToken);
        await realtime.OrderUpdatedAsync(OrderNotification.From(payment.Order!), cancellationToken);

        return new WebhookResult("processed", false);
    }

    private void IssueReceipt(Payment payment, Order order, DateTime now)
    {
        if (payment.Receipt is not null)
        {
            return;
        }

        var receipt = new Receipt
        {
            OrderId = order.Id,
            PaymentId = payment.Id,
            ReceiptNumber = DocumentNumbers.NewReceiptNumber(),
            IssuedAt = now,
            CreatedAt = now,
        };

        payment.Receipt = receipt;
        db.Receipts.Add(receipt);

        audit.Log(
            payment.ConfirmedByUserId,
            "receipt.issued",
            nameof(Receipt),
            receipt.Id,
            $"Receipt '{receipt.ReceiptNumber}' issued for order '{order.OrderNumber}'.");
    }

    private IQueryable<Order> QueryWithDetails() =>
        db.Orders
            .Include(order => order.Table)
            .Include(order => order.Items)
            .Include(order => order.Payments)
            .ThenInclude(payment => payment.Receipt);
}

public record WebhookResult(string Status, bool Duplicate);
