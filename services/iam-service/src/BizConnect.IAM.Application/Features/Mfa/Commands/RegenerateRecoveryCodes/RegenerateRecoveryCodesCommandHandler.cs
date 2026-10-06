using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.RegenerateRecoveryCodes;

public sealed class RegenerateRecoveryCodesCommandHandler(MfaService mfa) : IRequestHandler<RegenerateRecoveryCodesCommand, MfaRecoveryResult>
{
    public Task<MfaRecoveryResult> Handle(RegenerateRecoveryCodesCommand request, CancellationToken cancellationToken)
        => mfa.RegenerateAsync(request.AccountId, request.SessionId, request.Request.CurrentPassword, cancellationToken);
}
