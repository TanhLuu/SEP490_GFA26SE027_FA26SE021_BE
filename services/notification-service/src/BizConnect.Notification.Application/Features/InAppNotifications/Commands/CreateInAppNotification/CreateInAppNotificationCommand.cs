using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Commands.CreateInAppNotification;

public sealed record CreateInAppNotificationCommand(string Producer, InAppNotificationRequest Request) : ICommand<InAppNotificationResult>;
