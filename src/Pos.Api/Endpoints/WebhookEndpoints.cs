using Pos.Application.Services;

namespace Pos.Api.Endpoints;

public static class WebhookEndpoints
{
    public static IEndpointRouteBuilder MapWebhookEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/webhooks").WithTags("Webhooks");

        group.MapPost("/payments/{provider}", async (
                string provider,
                HttpRequest request,
                PaymentService payments,
                CancellationToken cancellationToken) =>
            {
                using var reader = new StreamReader(request.Body, leaveOpen: true);
                var payload = await reader.ReadToEndAsync(cancellationToken);
                var signature = request.Headers["X-Webhook-Signature"].FirstOrDefault();

                var result = await payments.HandleWebhookAsync(provider, payload, signature, cancellationToken);
                return Results.Ok(new { status = result.Status, duplicate = result.Duplicate });
            })
            .AllowAnonymous()
            .WithName("PaymentWebhook")
            .WithSummary("Provider webhook. HMAC-SHA256 signature and idempotent event id are required.");

        return app;
    }
}
