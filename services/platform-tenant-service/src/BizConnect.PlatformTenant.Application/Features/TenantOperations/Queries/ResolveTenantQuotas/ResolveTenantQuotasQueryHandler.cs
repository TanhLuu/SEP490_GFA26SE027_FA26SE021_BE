using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
public sealed class ResolveTenantQuotasQueryHandler(ITenantOperationsReader reader) : IRequestHandler<ResolveTenantQuotasQuery, EffectiveQuotasResponse>
{
    public async Task<EffectiveQuotasResponse> Handle(ResolveTenantQuotasQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var at = request.At;
        var tenant = await reader.TenantAsync(tenantId, cancellationToken) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var subscription = await LoadActiveSubscriptionAsync(tenantId, at, cancellationToken);
        var baselineRows = await reader.PlanQuotasAsync(subscription.PlanVersionId, cancellationToken);
        var quotas = baselineRows.Select(planQuota => new EffectiveQuotaResponse(planQuota.QuotaId, planQuota.Quota.Code, planQuota.Quota.Name, planQuota.Quota.Unit, planQuota.LimitValue, "PLAN")).OrderBy(item => item.Code).ToArray();
        return new EffectiveQuotasResponse(tenantId, tenant.Status == TenantStatus.ACTIVE, at.ToUniversalTime(), quotas);
    }

    private async Task<BizConnect.PlatformTenant.Domain.Entities.TenantSubscription> LoadActiveSubscriptionAsync(Guid tenantId, DateTimeOffset at, CancellationToken ct) => CurrentSubscriptionResolver.Resolve(await reader.SubscriptionsAsync(tenantId, ct), at) ?? throw new ConflictException("Tenant has no ACTIVE subscription for entitlement resolution.");
}
