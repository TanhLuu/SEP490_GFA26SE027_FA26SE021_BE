using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.B2B.Queries.GetReferralCapability;
public sealed class GetReferralCapabilityQueryHandler(ITenantPolicyStore store, TimeProvider clock, IMediator mediator) : IRequestHandler<GetReferralCapabilityQuery, ReferralCapability>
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
                enabled = (await mediator.Send(new ResolveTenantFeaturesQuery(r.TenantId, now), ct)).Features.SingleOrDefault(x => x.Code == "MEMBER_REFERRAL")?.OperationalEnabled == true;
        }

        return new ReferralCapability(r.TenantId, "MEMBER_REFERRAL", enabled, now);
    }, ct);
}
