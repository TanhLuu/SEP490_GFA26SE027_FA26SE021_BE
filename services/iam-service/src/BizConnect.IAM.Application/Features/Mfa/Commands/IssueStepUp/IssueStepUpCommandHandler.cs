using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.IssueStepUp;

/// <summary>
/// The signed-in owner proves presence again: current password, and a TOTP code when MFA is on (which also refreshes the
/// session's recent-MFA time). A stolen access token alone cannot obtain the proof. Runs under the account lock like
/// every other credential check, so bad MFA codes keep their lockout evidence.
/// </summary>
public sealed class IssueStepUpCommandHandler(MfaActions mfa, IMfaStore store, IStepUpTokenService tokens) : IRequestHandler<IssueStepUpCommand, StepUpResult>
{
    public Task<StepUpResult> Handle(IssueStepUpCommand request, CancellationToken ct)
    {
        var input = request.Request;
        if (!StepUpPurposes.Known(input.Purpose))
            throw new IamException("STEP_UP_PURPOSE_INVALID");
        return mfa.Run(request.AccountId, request.SessionId, null, async (context, cancel) =>
        {
            await mfa.CheckPassword(context, input.CurrentPassword, cancel);
            var factor = await store.ActiveAsync(request.AccountId, cancel);
            if (factor is not null)
            {
                if (string.IsNullOrWhiteSpace(input.Code))
                    throw MfaActions.Error("MFA_CODE_REQUIRED");
                await mfa.Accept(factor, input.Code.Trim(), context.Now, cancel);
                context.Session.MfaVerifiedAt = context.Now;
            }
            return tokens.Issue(request.AccountId, request.SessionId, input.Purpose, factor is not null, context.Now);
        }, ct);
    }
}
