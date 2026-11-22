using BizConnect.Notification.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkNotificationRead;

public sealed record MarkNotificationReadCommand(Guid AccountId, Guid NotificationId) : ICommand<Unit>;
