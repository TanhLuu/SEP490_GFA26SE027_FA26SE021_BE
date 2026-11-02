using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.ResolvePackageCapability;
public sealed class ResolvePackageCapabilityQueryHandler(ITenantPolicyStore store, TimeProvider clock, IMediator mediator) : IRequestHandler<ResolvePackageCapabilityQuery, PackageCapability>
{
    public Task<PackageCapability> Handle(ResolvePackageCapabilityQuery r, CancellationToken ct)
    {
        var tenantId = r.TenantId;
        var tenant = r.TenantId;
        var code = r.Code;
        return store.InSnapshotAsync(async () =>
        {
            var state = await store.TenantAsync(tenant, ct);
            var terms = await store.TermsAsync(tenant, false, ct);
            var at = clock.GetUtcNow();
            var operational = state?.Status == TenantStatus.ACTIVE && CurrentSubscriptionResolver.Resolve(terms, at)is not null;
            var definition = ImplementedCatalog.Definition.Features.SingleOrDefault(f => f.Code == code);
            var enabled = false;
            if (operational && definition is not null)
                enabled = definition.IsCore || (await mediator.Send(new ResolveTenantFeaturesQuery(tenant, at), ct)).Features.SingleOrDefault(f => f.Code == code)?.OperationalEnabled == true;
            var until = at.AddSeconds(10);
            foreach (var boundary in terms.SelectMany(t => new DateTimeOffset? [] { t.StartsAt, t.EndsAt }))
                if (boundary is { } time && time > at && time < until)
                    until = time;
            return new PackageCapability(tenant, code, enabled, at, until);
        }, ct);
    }
}
