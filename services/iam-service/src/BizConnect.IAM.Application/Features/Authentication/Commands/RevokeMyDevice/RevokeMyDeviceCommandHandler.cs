using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMyDevice;

public sealed class RevokeMyDeviceCommandHandler(SessionActions sessions) : IRequestHandler<RevokeMyDeviceCommand, Unit>
{
    public async Task<Unit> Handle(RevokeMyDeviceCommand request, CancellationToken cancellationToken)
    {
        await sessions.RevokeAsync(request.AccountId, null, request.DeviceId, "DEVICE_REVOKED", cancellationToken);
        return Unit.Value;
    }
}
