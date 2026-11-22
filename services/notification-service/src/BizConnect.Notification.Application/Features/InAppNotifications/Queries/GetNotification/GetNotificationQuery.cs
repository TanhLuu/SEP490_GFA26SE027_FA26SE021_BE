using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetNotification;

public sealed record GetNotificationQuery(Guid AccountId, Guid NotificationId) : IQuery<InAppNotificationView>;
