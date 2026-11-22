using BizConnect.IAM.Application.Features.Authentication;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaLogin;

public sealed class VerifyMfaLoginCommandHandler(MfaActions mfa) : IRequestHandler<VerifyMfaLoginCommand, TokenPair>
{
    public Task<TokenPair> Handle(VerifyMfaLoginCommand request, CancellationToken ct)
        => mfa.VerifyChallengeAsync(request.Request.ChallengeToken, request.Request.Code, false, ct);
}
