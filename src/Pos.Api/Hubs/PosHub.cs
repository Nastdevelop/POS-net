using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Pos.Api.Hubs;

[Authorize(Roles = "Cashier,Manager")]
public sealed class PosHub : Hub
{
    public const string CashierGroup = "cashier";

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, CashierGroup);
        await base.OnConnectedAsync();
    }
}
