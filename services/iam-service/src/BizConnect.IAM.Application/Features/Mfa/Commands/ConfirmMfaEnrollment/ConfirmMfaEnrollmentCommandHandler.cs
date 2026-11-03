using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmMfaEnrollment;

/// <summary>Completes mandatory enrollment: activates the factor, keeps only this session and issues its tokens.</summary>
public sealed class ConfirmMfaEnrollmentCommandHandler(MfaActions mfa, IMfaStore store, IMfaChallengeTokens challenges)
    : IRequestHandler<ConfirmMfaEnrollmentCommand, MfaEnrollmentResult>
{
    public Task<MfaEnrollmentResult> Handle(ConfirmMfaEnrollmentCommand request, CancellationToken ct)
    {
        var (factorId, code) = (request.Request.FactorId, request.Request.Code);
        var challenge = challenges.Validate(request.Request.ChallengeToken, "MFA_ENROLL");
        return mfa.Run(challenge.AccountId, challenge.SessionId, challenge, async (context, cancel) =>
        {
            await mfa.EnrollmentAllowed(context, cancel);
            var factor = await mfa.Pending(context, factorId, cancel);
            await mfa.Accept(factor, code, context.Now, cancel);
            var codes = mfa.GenerateCodes(factorId, context.Now);
            context.State.SecurityStamp = Guid.NewGuid(); context.State.UpdatedAt = context.Now;
            await store.RevokeOtherSessionsAsync(context.Account.AccountId, context.Session.SessionId, context.Now, cancel);
            var pair = await mfa.Promote(context, "otp", cancel);
            mfa.Event("MfaMandatoryEnrollmentCompleted", context, factorId, "otp");
            return new MfaEnrollmentResult { Tokens = pair, RecoveryCodes = codes };
        }, ct);
    }
}
