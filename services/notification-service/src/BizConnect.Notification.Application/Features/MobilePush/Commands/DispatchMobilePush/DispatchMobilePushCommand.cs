using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.MobilePush.Commands.DispatchMobilePush;

/// <summary>Settles at most one due Android push. False when nothing more should be tried right now: push is disabled,
/// nothing is due, or Firebase could not be reached.</summary>
public sealed record DispatchMobilePushCommand : ICommand<bool>;
