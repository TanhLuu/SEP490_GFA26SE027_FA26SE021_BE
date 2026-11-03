using BizConnect.IAM.Application.Features.Authentication;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaRecovery;

public sealed class VerifyMfaRecoveryCommandHandler(MfaActions mfa) : IRequestHandler<VerifyMfaRecoveryCommand, TokenPair>
{
    public Task<TokenPair> Handle(VerifyMfaRecoveryCommand request, CancellationToken ct)
        => mfa.VerifyChallengeAsync(request.Request.ChallengeToken, request.Request.RecoveryCode, true, ct);
}
