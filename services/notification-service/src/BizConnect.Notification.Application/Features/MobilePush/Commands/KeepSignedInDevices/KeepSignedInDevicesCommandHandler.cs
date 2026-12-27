using BizConnect.Notification.Application.Common;
using MediatR;

namespace BizConnect.Notification.Application.Features.MobilePush.Commands.KeepSignedInDevices;

public sealed class KeepSignedInDevicesCommandHandler(IMobilePushDeviceStore devices) : IRequestHandler<KeepSignedInDevicesCommand, int>
{
    public async Task<int> Handle(KeepSignedInDevicesCommand command, CancellationToken ct)
    {
        if (command.Accounts.Any(x => x.AccountId == Guid.Empty)) throw new AdminFault(400, "INVALID_PUSH_DEVICE");
        var revoked = 0;
        foreach (var account in command.Accounts)
            revoked += await devices.RevokeSignedOutAsync(account, command.ReadAt, ct);
        return revoked;
    }
}
