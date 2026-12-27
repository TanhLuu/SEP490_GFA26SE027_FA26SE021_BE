using System.Security.Claims;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Features.InAppNotifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BizConnect.Notification.API.Realtime;

/// <summary>Each connection joins only its own account group; clients cannot subscribe to anyone else.</summary>
[Authorize(Policy = InAppProducerAuthorization.AccountPolicy)]
public sealed class NotificationsHub : Hub
{
    internal static string Group(Guid account) => "notification-account:" + account.ToString("N");

    public override async Task OnConnectedAsync()
    {
        if (!Guid.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var account) || account == Guid.Empty)
        {
            Context.Abort();
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(account), Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }
}

/// <summary>Signals only, never a title or text: a connection can outlive the session that opened it (signed out from
/// another device), while the REST read each signal leads to is authorized again.</summary>
public sealed class SignalRInAppNotificationPublisher(IHubContext<NotificationsHub> hub) : IInAppNotificationPublisher
{
    public Task InboxChangedAsync(Guid accountId, CancellationToken ct) =>
        hub.Clients.Group(NotificationsHub.Group(accountId)).SendAsync("NotificationInboxChanged", new { }, ct);

    public async Task PublishAsync(IReadOnlyList<CreatedInAppNotification> created, CancellationToken ct)
    {
        foreach (var item in created)
            await hub.Clients.Group(NotificationsHub.Group(item.AccountId)).SendAsync("NotificationCreated",
                new { item.View.NotificationId, item.View.CreatedAt }, ct);
    }
}
