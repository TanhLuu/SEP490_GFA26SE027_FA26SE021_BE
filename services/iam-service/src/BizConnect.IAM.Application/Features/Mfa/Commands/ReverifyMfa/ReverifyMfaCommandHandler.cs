using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.ReverifyMfa;

public sealed class ReverifyMfaCommandHandler(MfaService mfa) : IRequestHandler<ReverifyMfaCommand, Unit>
{
    public async Task<Unit> Handle(ReverifyMfaCommand request, CancellationToken cancellationToken)
    {
        await mfa.ReverifyAsync(request.AccountId, request.SessionId, request.Request.Code, cancellationToken);
        return Unit.Value;
    }
}
