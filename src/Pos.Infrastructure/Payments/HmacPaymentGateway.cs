using System.Security.Cryptography;
using System.Text;
using Pos.Application.Contracts;
using Pos.Domain.Entities;

namespace Pos.Infrastructure.Payments;

public sealed class PaymentGatewayOptions
{
    public string Provider { get; init; } = "Simulated";

    public string WebhookSecret { get; init; } = string.Empty;

    public bool IsDefaultDevelopmentSecret { get; init; }

    public static PaymentGatewayOptions FromEnvironment()
    {
        var secret = Environment.GetEnvironmentVariable("PAYMENT_WEBHOOK_SECRET");
        var isDefault = string.IsNullOrWhiteSpace(secret);

        return new PaymentGatewayOptions
        {
            Provider = Environment.GetEnvironmentVariable("PAYMENT_PROVIDER") is { Length: > 0 } provider
                ? provider
                : "Simulated",
            WebhookSecret = isDefault ? "dev-only-webhook-secret-change-me" : secret!,
            IsDefaultDevelopmentSecret = isDefault,
        };
    }
}

/// <summary>
/// Deterministic gateway used until Midtrans/Xendit is chosen. It still verifies
/// webhook signatures with HMAC-SHA256 so the payment flow is not a security stub.
/// </summary>
public sealed class HmacPaymentGateway(PaymentGatewayOptions options) : IPaymentGateway
{
    public string Name => options.Provider;

    public Task<GatewayTransaction> CreateTransactionAsync(
        Order order,
        Payment payment,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new GatewayTransaction($"SIM-{Guid.NewGuid():N}", null));

    public bool VerifyWebhook(string payload, string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var provided = signature.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase)
            ? signature["sha256=".Length..]
            : signature;

        var expected = Convert.ToHexString(
            HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(options.WebhookSecret),
                Encoding.UTF8.GetBytes(payload)));

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(provided.ToLowerInvariant()),
            Encoding.ASCII.GetBytes(expected.ToLowerInvariant()));
    }
}
