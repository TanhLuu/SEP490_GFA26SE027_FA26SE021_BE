using MediatR;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Commands.DeleteAllNotifications;

public sealed record DeleteAllNotificationsCommand(Guid AccountId, DateTimeOffset Before) : IRequest<int>;
