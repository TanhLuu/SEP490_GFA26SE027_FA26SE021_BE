using BizConnect.Notification.Application.Common;
using MediatR;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkNotificationRead;

public sealed class MarkNotificationReadCommandHandler(IInAppNotificationStore store, TimeProvider clock)
    : IRequestHandler<MarkNotificationReadCommand, Unit>
{
    public async Task<Unit> Handle(MarkNotificationReadCommand command, CancellationToken ct)
    {
        if (!await store.MarkReadAsync(command.AccountId, command.NotificationId, clock.GetUtcNow(), ct))
            throw new AdminFault(404, "NOTIFICATION_NOT_FOUND");
        return Unit.Value;
    }
}
