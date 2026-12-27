using BizConnect.Notification.Application.Common;
using MediatR;

namespace BizConnect.Notification.Application.Features.MobilePush.Commands.RegisterPushDevice;

public sealed class RegisterPushDeviceCommandHandler(IMobilePushDeviceStore devices, IFcmRuntimeConfigurationSource configuration)
    : IRequestHandler<RegisterPushDeviceCommand, PushDeviceRegistration>
{
    public async Task<PushDeviceRegistration> Handle(RegisterPushDeviceCommand command, CancellationToken ct)
    {
        if (!(await configuration.GetStateAsync(ct)).Enabled) throw new AdminFault(503, "MOBILE_PUSH_DISABLED");
        MobilePushRules.Validate(command.AccountId, command.Request);
        return await devices.RegisterAsync(command.AccountId, command.SessionId, command.Request, ct);
    }
}
