using MediatR;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkAllNotificationsRead;

public sealed class MarkAllNotificationsReadCommandHandler(IInAppNotificationStore store, TimeProvider clock)
    : IRequestHandler<MarkAllNotificationsReadCommand, int>
{
    public Task<int> Handle(MarkAllNotificationsReadCommand command, CancellationToken ct) =>
        store.MarkAllReadAsync(command.AccountId, clock.GetUtcNow(), ct);
}
