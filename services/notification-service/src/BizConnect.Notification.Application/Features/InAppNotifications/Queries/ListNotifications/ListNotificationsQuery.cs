using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Queries.ListNotifications;

public sealed record ListNotificationsQuery(Guid AccountId, bool UnreadOnly, int Page, int PageSize) : IQuery<InAppNotificationPage>;
