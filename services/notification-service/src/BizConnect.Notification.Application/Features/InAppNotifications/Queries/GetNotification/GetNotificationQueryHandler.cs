using BizConnect.Notification.Application.Common;
using MediatR;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetNotification;

/// <summary>Another account's notification is reported as not found, never as forbidden.</summary>
public sealed class GetNotificationQueryHandler(IInAppNotificationStore store) : IRequestHandler<GetNotificationQuery, InAppNotificationView>
{
    public async Task<InAppNotificationView> Handle(GetNotificationQuery query, CancellationToken ct) =>
        await store.GetAsync(query.AccountId, query.NotificationId, ct) ?? throw new AdminFault(404, "NOTIFICATION_NOT_FOUND");
}
