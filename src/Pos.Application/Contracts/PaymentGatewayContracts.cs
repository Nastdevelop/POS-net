using Pos.Domain.Entities;

namespace Pos.Application.Contracts;

public interface IPaymentGateway
{
    string Name { get; }

    Task<GatewayTransaction> CreateTransactionAsync(Order order, Payment payment, CancellationToken cancellationToken = default);

    bool VerifyWebhook(string payload, string? signature);
}

public record GatewayTransaction(string ProviderReference, string? RedirectUrl);

public record CreatePaymentResponse(PaymentResponse Payment, string? RedirectUrl);
