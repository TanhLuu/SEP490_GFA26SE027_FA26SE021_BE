using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.MobilePush.Commands.DispatchMobilePush;

/// <summary>Delivers at most one due Android push; false when push is disabled or nothing is due.</summary>
public sealed record DispatchMobilePushCommand : ICommand<bool>;
