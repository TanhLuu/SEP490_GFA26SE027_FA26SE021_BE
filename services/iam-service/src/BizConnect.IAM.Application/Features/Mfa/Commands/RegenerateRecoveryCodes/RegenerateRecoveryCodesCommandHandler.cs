using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.RegenerateRecoveryCodes;

/// <summary>Replaces every recovery code; needs a recent MFA check and the current password.</summary>
public sealed class RegenerateRecoveryCodesCommandHandler(MfaActions mfa, IMfaStore store)
    : IRequestHandler<RegenerateRecoveryCodesCommand, MfaRecoveryResult>
{
    public Task<MfaRecoveryResult> Handle(RegenerateRecoveryCodesCommand request, CancellationToken ct)
        => mfa.Run(request.AccountId, request.SessionId, null, async (context, cancel) =>
        {
            var factor = await store.ActiveAsync(request.AccountId, cancel) ?? throw MfaActions.Error("MFA_NOT_ENABLED");
            mfa.Recent(context); await mfa.CheckPassword(context, request.Request.CurrentPassword, cancel);
            await store.ExpireCodesAsync(factor.FactorId, context.Now, cancel);
            var codes = mfa.GenerateCodes(factor.FactorId, context.Now);
            mfa.Event("MfaRecoveryCodesRegenerated", context, factor.FactorId, "recent_mfa");
            return new MfaRecoveryResult { RecoveryCodes = codes };
        }, ct);
}
