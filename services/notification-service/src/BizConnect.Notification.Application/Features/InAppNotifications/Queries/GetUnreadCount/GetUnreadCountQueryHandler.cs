using MediatR;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetUnreadCount;

public sealed class GetUnreadCountQueryHandler(IInAppNotificationStore store) : IRequestHandler<GetUnreadCountQuery, int>
{
    public Task<int> Handle(GetUnreadCountQuery query, CancellationToken ct) => store.UnreadCountAsync(query.AccountId, ct);
}
