using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.DisableTotp;

public sealed class DisableTotpCommandHandler(MfaService mfa) : IRequestHandler<DisableTotpCommand, Unit>
{
    public async Task<Unit> Handle(DisableTotpCommand request, CancellationToken cancellationToken)
    {
        await mfa.DisableAsync(request.AccountId, request.SessionId, request.Request.CurrentPassword, cancellationToken);
        return Unit.Value;
    }
}
