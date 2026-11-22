using BizConnect.Notification.Application.Common;
using MediatR;

namespace BizConnect.Notification.Application.Features.MobilePush.Commands.RevokePushDevices;

public sealed class RevokePushDevicesCommandHandler(IMobilePushDeviceStore devices) : IRequestHandler<RevokePushDevicesCommand, Unit>
{
    public async Task<Unit> Handle(RevokePushDevicesCommand command, CancellationToken ct)
    {
        if (command.AccountId == Guid.Empty || command.DeviceId == Guid.Empty) throw new AdminFault(400, "INVALID_PUSH_DEVICE");
        await devices.RevokeAsync(command.AccountId, command.DeviceId, ct);
        return Unit.Value;
    }
}
