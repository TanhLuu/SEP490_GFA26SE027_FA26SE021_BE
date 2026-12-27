using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.MobilePush.Commands.KeepSignedInDevices;

/// <summary>Stops pushes to phones of these accounts whose session is no longer signed in; returns how many were stopped.</summary>
public sealed record KeepSignedInDevicesCommand(IReadOnlyList<SignedInAccount> Accounts, DateTimeOffset ReadAt) : ICommand<int>;
