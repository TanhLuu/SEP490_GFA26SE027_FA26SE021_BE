using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.SetupTotp;

/// <summary>Starts TOTP enrollment, or a reset of the active factor after a recent MFA check.</summary>
public sealed class SetupTotpCommandHandler(MfaActions mfa, IMfaStore store) : IRequestHandler<SetupTotpCommand, MfaSetupResult>
{
    public Task<MfaSetupResult> Handle(SetupTotpCommand request, CancellationToken ct)
        => mfa.Run(request.AccountId, request.SessionId, null, async (context, cancel) =>
        {
            await mfa.CheckPassword(context, request.Request.CurrentPassword, cancel);
            var active = await store.ActiveAsync(request.AccountId, cancel);
            if (request.Reset) { if (active is null) throw MfaActions.Error("MFA_NOT_ENABLED"); mfa.Recent(context); }
            else if (active is not null) throw new IamException("MFA_ALREADY_ENABLED", ErrorKind.Conflict);
            return await mfa.Begin(context, cancel);
        }, ct);
}
