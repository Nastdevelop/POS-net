using Microsoft.AspNetCore.SignalR;
using Pos.Api.Hubs;
using Pos.Application.Common;

namespace Pos.Api.Notifications;

public sealed class SignalRPosNotifier(IHubContext<PosHub> hub) : IPosRealtimeNotifier
{
    public Task OrderCreatedAsync(OrderNotification notification, CancellationToken cancellationToken = default) =>
        hub.Clients.Group(PosHub.CashierGroup)
            .SendAsync("orderCreated", notification, cancellationToken);

    public Task OrderUpdatedAsync(OrderNotification notification, CancellationToken cancellationToken = default) =>
        hub.Clients.Group(PosHub.CashierGroup)
            .SendAsync("orderUpdated", notification, cancellationToken);
}
