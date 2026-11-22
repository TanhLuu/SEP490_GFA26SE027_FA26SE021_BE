using BizConnect.Notification.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.Notification.Application.Features.MobilePush.Commands.RevokePushDevices;

/// <summary>Revokes one device of the account, or every device when DeviceId is null.</summary>
public sealed record RevokePushDevicesCommand(Guid AccountId, Guid? DeviceId) : ICommand<Unit>;
