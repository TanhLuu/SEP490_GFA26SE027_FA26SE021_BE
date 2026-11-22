using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.ReverifyMfa;

/// <summary>Refreshes the session's recent-MFA time before a sensitive action.</summary>
public sealed class ReverifyMfaCommandHandler(MfaActions mfa, IMfaStore store) : IRequestHandler<ReverifyMfaCommand, Unit>
{
    public async Task<Unit> Handle(ReverifyMfaCommand request, CancellationToken ct)
    {
        await mfa.Run(request.AccountId, request.SessionId, null, async (context, cancel) =>
        {
            var factor = await store.ActiveAsync(request.AccountId, cancel) ?? throw MfaActions.Error("MFA_NOT_ENABLED");
            await mfa.Accept(factor, request.Request.Code, context.Now, cancel);
            context.Session.MfaVerifiedAt = context.Now;
            return true;
        }, ct);
        return Unit.Value;
    }
}
