using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkAllNotificationsRead;

/// <summary>Returns how many unread notifications were marked read.</summary>
public sealed record MarkAllNotificationsReadCommand(Guid AccountId) : ICommand<int>;
