using MediatR;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantUsage;
public sealed class GetTenantUsageQueryHandler(ITenantOperationsReader reader, ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, TenantOperationsActions tenantOperationsActions, ITenantLiveUsageReader? liveUsage = null) : IRequestHandler<GetTenantUsageQuery, IReadOnlyList<TenantUsageResponse>>
{
    public async Task<IReadOnlyList<TenantUsageResponse>> Handle(GetTenantUsageQuery message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.tenantId;
        Guid? quotaId = message.quotaId;
        DateTimeOffset? periodStart = message.periodStart;
        DateTimeOffset? periodEnd = message.periodEnd;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.UsageRead);
        if (periodStart.HasValue && periodEnd.HasValue && periodEnd <= periodStart)
        {
            throw new ApplicationValidationException("periodEnd must be later than periodStart.");
        }

        var now = timeProvider.GetUtcNow();
        {
            if (await reader.TenantAsync(tenantId, cancellationToken)is null)
                throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            if (liveUsage is null)
                throw new InvalidOperationException("Live usage reader must be configured.");
            var company = await liveUsage.ReadAsync(tenantId, cancellationToken);
            var quotas = (await tenantOperationsActions.ResolveTenantQuotasAsync(tenantId, now, cancellationToken)).Quotas;
            var rows = new List<TenantUsageResponse>();
            foreach (var quota in quotas.Where(q => !quotaId.HasValue || q.QuotaId == quotaId))
            {
                decimal? used = quota.Code == "ACTIVE_MEMBERS" ? company.ActiveMembers + company.ReservedMembers : null;
                if (quota.Code == "AI_ANALYSES_PER_MONTH")
                    used = (await liveUsage.AnalysesAsync(tenantId, cancellationToken)).AnalysesUsed;
                if (used is null)
                    continue; // Per-member allowance is not an association-wide consumed total.
                rows.Add(new(new(quota.QuotaId, quota.Code, quota.Name, quota.Unit), used.Value, quota.LimitValue, quota.LimitValue > 0 ? used.Value / quota.LimitValue * 100 : null, company.PeriodStart, company.PeriodEnd, company.ObservedAt));
            }

            return rows;
        }
    }
}
