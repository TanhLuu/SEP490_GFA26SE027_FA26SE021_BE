using BizConnect.IAM.Application.Features.Authentication;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaLogin;

public sealed class VerifyMfaLoginCommandHandler(MfaService mfa) : IRequestHandler<VerifyMfaLoginCommand, TokenPair>
{
    public Task<TokenPair> Handle(VerifyMfaLoginCommand request, CancellationToken cancellationToken)
        => mfa.VerifyLoginAsync(request.Request.ChallengeToken, request.Request.Code, ct: cancellationToken);
}
