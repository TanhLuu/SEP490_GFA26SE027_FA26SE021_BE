using MediatR;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Queries.ListNotifications;

public sealed class ListNotificationsQueryHandler(IInAppNotificationStore store) : IRequestHandler<ListNotificationsQuery, InAppNotificationPage>
{
    public Task<InAppNotificationPage> Handle(ListNotificationsQuery query, CancellationToken ct)
    {
        InAppNotificationRules.Page(query.Page, query.PageSize);
        return store.ListAsync(query.AccountId, query.UnreadOnly, query.Page, query.PageSize, ct);
    }
}
