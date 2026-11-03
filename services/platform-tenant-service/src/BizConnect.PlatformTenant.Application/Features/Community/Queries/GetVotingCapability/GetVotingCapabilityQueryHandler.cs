using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.Community.Queries.GetVotingCapability;
public sealed class GetVotingCapabilityQueryHandler(ITenantPolicyStore store, TimeProvider clock, TenantOperationsActions tenantOperationsActions) : IRequestHandler<GetVotingCapabilityQuery, VotingCapability>
{
    public Task<VotingCapability> Handle(GetVotingCapabilityQuery r, CancellationToken ct) => store.InSnapshotAsync(async () =>
    {
        // One read snapshot across the existing multi-query resolver. No writes/sequence allocation/domain versions.
        var tenant = await store.TenantAsync(r.TenantId, ct);
        var now = clock.GetUtcNow();
        var enabled = false;
        if (tenant?.Status == TenantStatus.ACTIVE)
        {
            var terms = await store.TermsAsync(r.TenantId, false, ct);
            if (CurrentSubscriptionResolver.Resolve(terms, now)is not null)
                enabled = (await tenantOperationsActions.ResolveTenantFeaturesAsync(r.TenantId, now, ct)).Features.SingleOrDefault(x => x.Code == "VOTING")?.OperationalEnabled == true;
        }

        return new VotingCapability(r.TenantId, "VOTING", enabled, now);
    }, ct);
}
