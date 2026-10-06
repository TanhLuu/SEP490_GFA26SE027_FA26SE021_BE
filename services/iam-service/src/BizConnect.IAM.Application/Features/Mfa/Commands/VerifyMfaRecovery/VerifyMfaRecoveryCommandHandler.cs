using BizConnect.IAM.Application.Features.Authentication;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaRecovery;

public sealed class VerifyMfaRecoveryCommandHandler(MfaService mfa) : IRequestHandler<VerifyMfaRecoveryCommand, TokenPair>
{
    public Task<TokenPair> Handle(VerifyMfaRecoveryCommand request, CancellationToken cancellationToken)
        => mfa.VerifyLoginAsync(request.Request.ChallengeToken, request.Request.RecoveryCode, true, cancellationToken);
}
