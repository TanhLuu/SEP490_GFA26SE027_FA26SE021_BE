using BizConnect.Notification.Application.Common;
using MediatR;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Commands.DeleteAllNotifications;

public sealed class DeleteAllNotificationsCommandHandler(IInAppNotificationStore store,
    IInAppNotificationPublisher publisher, TimeProvider clock) : IRequestHandler<DeleteAllNotificationsCommand, int>
{
    public async Task<int> Handle(DeleteAllNotificationsCommand command, CancellationToken ct)
    {
        if (command.AccountId == Guid.Empty || command.Before == default || command.Before > clock.GetUtcNow())
            throw new AdminFault(400, "INVALID_NOTIFICATION_DELETE_BEFORE");
        var deleted = await store.DeleteAllAsync(command.AccountId, command.Before.ToUniversalTime(), ct);
        try { await publisher.InboxChangedAsync(command.AccountId, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* A reconnect re-reads the committed inbox. */ }
        return deleted;
    }
}
