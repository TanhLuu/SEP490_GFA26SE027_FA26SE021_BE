using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmTotp;

public sealed class ConfirmTotpCommandHandler(MfaService mfa) : IRequestHandler<ConfirmTotpCommand, MfaRecoveryResult>
{
    public Task<MfaRecoveryResult> Handle(ConfirmTotpCommand request, CancellationToken cancellationToken)
        => mfa.ConfirmAsync(request.AccountId, request.SessionId, request.Request.FactorId, request.Request.Code, request.Reset, cancellationToken);
}
