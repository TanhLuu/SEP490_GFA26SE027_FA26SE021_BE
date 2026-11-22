using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMySession;

public sealed class RevokeMySessionCommandHandler(SessionActions sessions) : IRequestHandler<RevokeMySessionCommand, Unit>
{
    public async Task<Unit> Handle(RevokeMySessionCommand request, CancellationToken cancellationToken)
    {
        await sessions.RevokeAsync(request.AccountId, request.TargetSessionId, null, "USER_REVOKED_SESSION", cancellationToken);
        return Unit.Value;
    }
}
