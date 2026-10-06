using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMySession;

public sealed class RevokeMySessionCommandHandler(AuthenticationService authentication) : IRequestHandler<RevokeMySessionCommand, Unit>
{
    public async Task<Unit> Handle(RevokeMySessionCommand request, CancellationToken cancellationToken)
    {
        await authentication.RevokeSessionAsync(request.AccountId, request.TargetSessionId, cancellationToken);
        return Unit.Value;
    }
}
