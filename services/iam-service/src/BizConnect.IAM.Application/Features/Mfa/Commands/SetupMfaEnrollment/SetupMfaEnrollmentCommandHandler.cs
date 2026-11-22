using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.SetupMfaEnrollment;

/// <summary>Starts the mandatory enrollment a policy requires before the first login completes.</summary>
public sealed class SetupMfaEnrollmentCommandHandler(MfaActions mfa, IMfaChallengeTokens challenges)
    : IRequestHandler<SetupMfaEnrollmentCommand, MfaSetupResult>
{
    public Task<MfaSetupResult> Handle(SetupMfaEnrollmentCommand request, CancellationToken ct)
    {
        var challenge = challenges.Validate(request.Request.ChallengeToken, "MFA_ENROLL");
        return mfa.Run(challenge.AccountId, challenge.SessionId, challenge, async (context, cancel) =>
        {
            await mfa.EnrollmentAllowed(context, cancel);
            return await mfa.Begin(context, cancel);
        }, ct);
    }
}
