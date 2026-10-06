using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMyDevice;

public sealed class RevokeMyDeviceCommandHandler(AuthenticationService authentication) : IRequestHandler<RevokeMyDeviceCommand, Unit>
{
    public async Task<Unit> Handle(RevokeMyDeviceCommand request, CancellationToken cancellationToken)
    {
        await authentication.RevokeDeviceAsync(request.AccountId, request.DeviceId, cancellationToken);
        return Unit.Value;
    }
}
