using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Queries.GetMfaStatus;

public sealed class GetMfaStatusQueryHandler(MfaActions mfa, IMfaStore store, IMfaRequirementEvaluator requirements)
    : IRequestHandler<GetMfaStatusQuery, MfaStatus>
{
    public Task<MfaStatus> Handle(GetMfaStatusQuery request, CancellationToken ct)
        => mfa.Run(request.AccountId, request.SessionId, null, async (context, cancel) =>
        {
            var factor = await store.ActiveAsync(request.AccountId, cancel);
            var decision = await requirements.EvaluateAsync(request.AccountId, context.Now, cancel);
            return new MfaStatus(factor is not null, factor is null ? null : "TOTP", factor?.VerifiedAt,
                factor is null ? 0 : await store.RemainingAsync(factor.FactorId, context.Now, cancel), decision.RequiredByPolicy);
        }, ct);
}
