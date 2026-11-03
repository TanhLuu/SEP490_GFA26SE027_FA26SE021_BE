using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmTotp;

/// <summary>Activates the pending factor, issues recovery codes and signs the account out everywhere.</summary>
public sealed class ConfirmTotpCommandHandler(MfaActions mfa, IMfaStore store, IAccountLifecycleStore accounts)
    : IRequestHandler<ConfirmTotpCommand, MfaRecoveryResult>
{
    public Task<MfaRecoveryResult> Handle(ConfirmTotpCommand request, CancellationToken ct)
        => mfa.Run(request.AccountId, request.SessionId, null, async (context, cancel) =>
        {
            var (factorId, code, reset) = (request.Request.FactorId, request.Request.Code, request.Reset);
            var active = await store.ActiveAsync(request.AccountId, cancel);
            if (reset) { if (active is null) throw MfaActions.Error("MFA_NOT_ENABLED"); mfa.Recent(context); }
            else if (active is not null) throw new IamException("MFA_ALREADY_ENABLED", ErrorKind.Conflict);
            var factor = await mfa.Pending(context, factorId, cancel);
            await mfa.Accept(factor, code, context.Now, cancel);
            if (active is not null) await store.RevokeFactorAsync(active.FactorId, context.Now, cancel);
            var codes = mfa.GenerateCodes(factor.FactorId, context.Now);
            context.State.SecurityStamp = Guid.NewGuid(); context.State.UpdatedAt = context.Now;
            await accounts.RevokeSessionsAsync(request.AccountId, context.Now, cancel);
            mfa.Event(reset ? "MfaResetCompleted" : "MfaEnabled", context, factorId, "otp");
            return new MfaRecoveryResult { RecoveryCodes = codes, RequiresReauthentication = true };
        }, ct);
}
