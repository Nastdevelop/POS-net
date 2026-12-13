using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pos.Application.Contracts;
using Pos.Domain.Enums;

namespace Pos.IntegrationTests;

public class PosFlowTests(PosApiFactory factory) : IClassFixture<PosApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task Qr_cash_order_flow_issues_receipt_and_tracks_status()
    {
        using var anonymous = factory.CreateClient();

        var unauthorized = await anonymous.GetAsync("/api/v1/cashier/orders");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var manager = await CreateManagerClientAsync();
        var suffix = NewSuffix();

        var category = await ReadAsync<CategoryResponse>(await manager.PostAsync(
            "/api/v1/manager/categories",
            JsonContent.Create(new CategoryRequest($"Food {suffix}", null), options: Json)));

        var menu = await ReadAsync<MenuResponse>(await manager.PostAsync(
            "/api/v1/manager/menus",
            JsonContent.Create(new MenuRequest(category.Id, $"Dish {suffix}", null, 25_000m, null), options: Json)));

        var table = await ReadAsync<TableResponse>(await manager.PostAsync(
            "/api/v1/manager/tables",
            JsonContent.Create(new TableRequest($"T-{suffix}"), options: Json)));

        var cashierEmail = $"cashier-{suffix}@pos.test";
        await ReadAsync<CashierResponse>(await manager.PostAsync(
            "/api/v1/manager/cashiers",
            JsonContent.Create(new CashierRequest($"Cashier {suffix}", cashierEmail, "CashierPass123!"), options: Json)));

        var created = await ReadAsync<CreatePublicOrderResponse>(await anonymous.PostAsync(
            "/api/v1/public/orders",
            JsonContent.Create(
                new CreatePublicOrderRequest(table.QrToken, [new OrderItemRequest(menu.Id, 2, "Less sugar")]),
                options: Json)));

        Assert.Equal(50_000m, created.Order.Subtotal);
        Assert.Equal(50_000m, created.Order.GrandTotal);
        Assert.Equal(OrderStatus.Pending, created.Order.Status);
        Assert.Equal(OrderSource.QrCustomer, created.Order.Source);
        Assert.Single(created.Order.Items);
        Assert.Equal($"Dish {suffix}", created.Order.Items[0].Name);
        Assert.Equal(2, created.Order.Items[0].Quantity);

        // The order access token is mandatory for customer calls.
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync($"/api/v1/public/orders/{created.Order.Id}")).StatusCode);

        using var customer = factory.CreateClient();
        customer.DefaultRequestHeaders.Add("X-Order-Token", created.AccessToken);

        var fetched = await ReadAsync<OrderResponse>(
            await customer.GetAsync($"/api/v1/public/orders/{created.Order.Id}"));
        Assert.Equal(created.Order.Id, fetched.Id);

        var payment = await ReadAsync<CreatePaymentResponse>(await customer.PostAsync(
            $"/api/v1/public/orders/{created.Order.Id}/payments",
            JsonContent.Create(new CreatePaymentRequest(PaymentMethod.Cash), options: Json)));
        Assert.Equal(PaymentStatus.Pending, payment.Payment.Status);
        Assert.Equal(50_000m, payment.Payment.Amount);

        using var cashier = factory.CreateClient();
        var cashierAuth = await ReadAsync<AuthResponse>(await cashier.PostAsync(
            "/api/v1/auth/login",
            JsonContent.Create(new LoginRequest(cashierEmail, "CashierPass123!"), options: Json)));
        Assert.Equal("Cashier", cashierAuth.User.Role);
        cashier.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cashierAuth.Token);

        var paid = await ReadAsync<OrderResponse>(await cashier.PostAsync(
            $"/api/v1/cashier/orders/{created.Order.Id}/confirm-cash",
            null));
        Assert.Equal(OrderStatus.Cooking, paid.Status);
        Assert.Equal(PaymentStatus.Paid, paid.Payments.Single().Status);
        Assert.NotNull(paid.Receipt);

        var ready = await ReadAsync<OrderResponse>(await cashier.PatchAsJsonAsync(
            $"/api/v1/cashier/orders/{created.Order.Id}/status",
            new UpdateOrderStatusRequest(OrderStatus.Ready, "Ready to serve"),
            Json));
        Assert.Equal(OrderStatus.Ready, ready.Status);

        var receipt = await ReadAsync<ReceiptDetailResponse>(
            await customer.GetAsync($"/api/v1/public/orders/{created.Order.Id}/receipt"));
        Assert.StartsWith("RCPT-", receipt.ReceiptNumber);
        Assert.Equal(created.Order.OrderNumber, receipt.OrderNumber);
        Assert.Equal(PaymentMethod.Cash, receipt.PaymentMethod);
        Assert.Equal(50_000m, receipt.GrandTotal);
        Assert.Single(receipt.Items);

        var reprinted = await ReadAsync<ReceiptDetailResponse>(await cashier.PostAsync(
            $"/api/v1/cashier/orders/{created.Order.Id}/receipt/reprint",
            null));
        Assert.Equal(receipt.ReceiptNumber, reprinted.ReceiptNumber);
    }

    [Fact]
    public async Task Gateway_webhook_is_verified_idempotent_and_moves_order_to_cooking()
    {
        using var manager = await CreateManagerClientAsync();
        var suffix = NewSuffix();

        var category = await ReadAsync<CategoryResponse>(await manager.PostAsync(
            "/api/v1/manager/categories",
            JsonContent.Create(new CategoryRequest($"Food {suffix}", null), options: Json)));

        var menu = await ReadAsync<MenuResponse>(await manager.PostAsync(
            "/api/v1/manager/menus",
            JsonContent.Create(new MenuRequest(category.Id, $"Dish {suffix}", null, 20_000m, null), options: Json)));

        var table = await ReadAsync<TableResponse>(await manager.PostAsync(
            "/api/v1/manager/tables",
            JsonContent.Create(new TableRequest($"T-{suffix}"), options: Json)));

        using var anonymous = factory.CreateClient();
        var order = await ReadAsync<CreatePublicOrderResponse>(await anonymous.PostAsync(
            "/api/v1/public/orders",
            JsonContent.Create(
                new CreatePublicOrderRequest(table.QrToken, [new OrderItemRequest(menu.Id, 1, null)]),
                options: Json)));

        using var customer = factory.CreateClient();
        customer.DefaultRequestHeaders.Add("X-Order-Token", order.AccessToken);

        var payment = await ReadAsync<CreatePaymentResponse>(await customer.PostAsync(
            $"/api/v1/public/orders/{order.Order.Id}/payments",
            JsonContent.Create(new CreatePaymentRequest(PaymentMethod.PaymentGateway), options: Json)));

        Assert.Equal(PaymentStatus.Pending, payment.Payment.Status);
        Assert.Equal("Simulated", payment.Payment.Provider);
        Assert.False(string.IsNullOrWhiteSpace(payment.Payment.ProviderReference));
        var providerReference = payment.Payment.ProviderReference!;

        var payload = JsonSerializer.Serialize(new
        {
            eventId = $"evt-{suffix}",
            providerReference,
            amount = 20_000m,
            currency = "IDR",
            status = "paid",
        }, Json);

        using var webhooks = factory.CreateClient();

        var forged = await PostWebhookAsync(webhooks, payload, "sha256=0000");
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);

        var accepted = await ReadAsync<WebhookResponse>(await PostWebhookAsync(webhooks, payload, Sign(payload)));
        Assert.Equal("processed", accepted.Status);
        Assert.False(accepted.Duplicate);

        var duplicate = await ReadAsync<WebhookResponse>(await PostWebhookAsync(webhooks, payload, Sign(payload)));
        Assert.True(duplicate.Duplicate);

        var updated = await ReadAsync<OrderResponse>(
            await customer.GetAsync($"/api/v1/public/orders/{order.Order.Id}"));
        Assert.Equal(OrderStatus.Cooking, updated.Status);
        Assert.Equal(PaymentStatus.Paid, updated.Payments.Single().Status);
        Assert.NotNull(updated.Receipt);

        var mismatchedPayload = JsonSerializer.Serialize(new
        {
            eventId = $"evt-mismatch-{suffix}",
            providerReference,
            amount = 1m,
            currency = "IDR",
            status = "paid",
        }, Json);

        var ignored = await ReadAsync<WebhookResponse>(
            await PostWebhookAsync(webhooks, mismatchedPayload, Sign(mismatchedPayload)));
        Assert.Equal("ignored", ignored.Status);

        var stillPaid = await ReadAsync<OrderResponse>(
            await customer.GetAsync($"/api/v1/public/orders/{order.Order.Id}"));
        Assert.Equal(PaymentStatus.Paid, stillPaid.Payments.Single().Status);
    }

    private async Task<HttpClient> CreateManagerClientAsync()
    {
        var client = factory.CreateClient();
        var auth = await ReadAsync<AuthResponse>(await client.PostAsync(
            "/api/v1/auth/login",
            JsonContent.Create(
                new LoginRequest(PosApiFactory.ManagerEmail, PosApiFactory.ManagerPassword),
                options: Json)));

        Assert.Equal("Manager", auth.User.Role);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    private static string NewSuffix() => Guid.NewGuid().ToString("N")[..8];

    private static string Sign(string payload) =>
        "sha256=" + Convert.ToHexString(
            HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(PosApiFactory.WebhookSecret),
                Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

    private static Task<HttpResponseMessage> PostWebhookAsync(HttpClient client, string payload, string signature)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/payments/Simulated")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };

        request.Headers.Add("X-Webhook-Signature", signature);
        return client.SendAsync(request);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(
            response.IsSuccessStatusCode,
            $"Expected a success status but got {(int)response.StatusCode}: {body}");

        return JsonSerializer.Deserialize<T>(body, Json)
               ?? throw new InvalidOperationException($"Response body could not be read as {typeof(T).Name}.");
    }

    private sealed record WebhookResponse(string Status, bool Duplicate);
}
