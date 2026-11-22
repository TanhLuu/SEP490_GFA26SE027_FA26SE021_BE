using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetUnreadCount;

public sealed record GetUnreadCountQuery(Guid AccountId) : IQuery<int>;
