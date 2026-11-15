using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetQuotaPolicy;
public sealed class GetQuotaPolicyQueryHandler(ITenantPolicyStore store, TimeProvider clock, TenantOperationsActions tenantOperationsActions) : IRequestHandler<GetQuotaPolicyQuery, QuotaPolicy>
{
    public Task<QuotaPolicy> Handle(GetQuotaPolicyQuery r, CancellationToken ct)
    {
        var tenantId = r.TenantId;
        var tenant = r.TenantId;
        var code = r.Code;
        return store.InSnapshotAsync(async () =>
        {
            var tenant = await store.TenantAsync(tenantId, ct);
            var terms = await store.TermsAsync(tenantId, false, ct);
            var at = clock.GetUtcNow();
            var current = CurrentSubscriptionResolver.Resolve(terms, at);
            var operational = tenant?.Status == TenantStatus.ACTIVE && current is not null;
            var featureCode = ImplementedCatalog.Definition.Quotas.SingleOrDefault(q => q.Code == code)?.FeatureCode;
            if (operational && featureCode is not null && !ImplementedCatalog.Definition.Features.Any(f => f.Code == featureCode && f.IsCore))
            {
                var effective = await tenantOperationsActions.ResolveTenantFeaturesAsync(tenantId, at, ct);
                operational = effective.Features.SingleOrDefault(f => f.Code == featureCode)?.OperationalEnabled == true;
            }

            decimal? limit = null;
            if (operational)
                limit = (await tenantOperationsActions.ResolveTenantQuotasAsync(tenantId, at, ct)).Quotas.SingleOrDefault(q => q.Code == code)?.LimitValue;
            var until = at.AddSeconds(10);
            foreach (var boundary in terms.SelectMany(t => new DateTimeOffset? [] { t.StartsAt, t.EndsAt }))
                if (boundary is { } time && time > at && time < until)
                    until = time;
            return new QuotaPolicy(tenantId, code, operational, limit, at, until, tenant?.Status.ToString() ?? "NOT_FOUND");
        }, ct);
    }
}
