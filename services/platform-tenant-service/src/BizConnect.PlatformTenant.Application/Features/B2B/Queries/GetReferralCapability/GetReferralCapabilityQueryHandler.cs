using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.B2B.Queries.GetReferralCapability;
public sealed class GetReferralCapabilityQueryHandler(ITenantPolicyStore store, TimeProvider clock, TenantOperationsActions tenantOperationsActions) : IRequestHandler<GetReferralCapabilityQuery, ReferralCapability>
{
    public Task<ReferralCapability> Handle(GetReferralCapabilityQuery r, CancellationToken ct) => store.InSnapshotAsync(async () =>
    {
        // One read snapshot across the existing multi-query resolver. No writes/sequence allocation/domain versions.
        var tenant = await store.TenantAsync(r.TenantId, ct);
        var now = clock.GetUtcNow();
        var enabled = false;
        if (tenant?.Status == TenantStatus.ACTIVE)
        {
            var terms = await store.TermsAsync(r.TenantId, false, ct);
            if (CurrentSubscriptionResolver.Resolve(terms, now)is not null)
                enabled = (await tenantOperationsActions.ResolveTenantFeaturesAsync(r.TenantId, now, ct)).Features.SingleOrDefault(x => x.Code == "MEMBER_REFERRAL")?.OperationalEnabled == true;
        }

        return new ReferralCapability(r.TenantId, "MEMBER_REFERRAL", enabled, now);
    }, ct);
}
