using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.DisableTotp;

/// <summary>Removes the factor unless a policy requires MFA for this account, then signs out everywhere.</summary>
public sealed class DisableTotpCommandHandler(MfaActions mfa, IMfaStore store, IMfaRequirementEvaluator requirements,
    IAccountLifecycleStore accounts) : IRequestHandler<DisableTotpCommand, Unit>
{
    public async Task<Unit> Handle(DisableTotpCommand request, CancellationToken ct)
    {
        var account = request.AccountId;
        await mfa.Run(account, request.SessionId, null, async (context, cancel) =>
        {
            var factor = await store.ActiveAsync(account, cancel) ?? throw MfaActions.Error("MFA_NOT_ENABLED");
            mfa.Recent(context); await mfa.CheckPassword(context, request.Request.CurrentPassword, cancel);
            if ((await requirements.EvaluateAsync(account, context.Now, cancel)).RequiredByPolicy)
                throw new IamException("MFA_REQUIRED_BY_POLICY", ErrorKind.Forbidden);
            await store.RevokeFactorAsync(factor.FactorId, context.Now, cancel);
            await store.RevokePendingAsync(account, context.Now, cancel);
            context.State.SecurityStamp = Guid.NewGuid(); context.State.UpdatedAt = context.Now;
            await accounts.RevokeSessionsAsync(account, context.Now, cancel);
            mfa.Event("MfaDisabled", context, factor.FactorId, "recent_mfa");
            return true;
        }, ct);
        return Unit.Value;
    }
}
