using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public sealed class TenantOperationsActions(ITenantOperationsReader reader)
{
    public async Task<EffectiveEntitlementsResponse> ResolveTenantFeaturesAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var tenant = await reader.TenantAsync(tenantId, cancellationToken) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var subscriptions = await reader.SubscriptionsAsync(tenantId, cancellationToken);
        var subscription = CurrentSubscriptionResolver.Resolve(subscriptions, at);
        if (subscription is null && tenant.Status == TenantStatus.ACTIVE)
            throw new ConflictException("Tenant has no ACTIVE subscription for entitlement resolution.");
        var definitions = await reader.FeaturesAsync(cancellationToken);
        var baseline = subscription is null ? new Dictionary<Guid, bool>() : (await reader.PlanFeaturesAsync(subscription.PlanVersionId, cancellationToken)).ToDictionary(id => id, _ => true);
        var preferences = (await reader.PreferencesAsync(tenantId, cancellationToken)).ToDictionary(item => item.SettingKey);
        var features = definitions.OrderBy(item => item.Code).Select(definition =>
        {
            preferences.TryGetValue(TenantFeaturePreferences.Key(definition.Code), out var preference);
            if (ImplementedCatalog.Definition.Features.Any(f => f.Code == definition.Code && f.IsCore))
                return new EffectiveFeatureResponse(definition.FeatureId, definition.Code, definition.Name, subscription is not null, "BASIC", true, subscription is not null && tenant.Status == TenantStatus.ACTIVE);
            return TenantFeaturePreferences.Resolve(definition, baseline.GetValueOrDefault(definition.FeatureId), preference, tenant.Status);
        }).ToArray();
        return new EffectiveEntitlementsResponse(tenantId, tenant.Status == TenantStatus.ACTIVE, at.ToUniversalTime(), features);
    }

    public async Task<EffectiveQuotasResponse> ResolveTenantQuotasAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var tenant = await reader.TenantAsync(tenantId, cancellationToken) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var subscription = await LoadActiveSubscriptionAsync(tenantId, at, cancellationToken);
        var baselineRows = await reader.PlanQuotasAsync(subscription.PlanVersionId, cancellationToken);
        var quotas = baselineRows.Select(planQuota => new EffectiveQuotaResponse(planQuota.QuotaId, planQuota.Quota.Code, planQuota.Quota.Name, planQuota.Quota.Unit, planQuota.LimitValue, "PLAN")).OrderBy(item => item.Code).ToArray();
        return new EffectiveQuotasResponse(tenantId, tenant.Status == TenantStatus.ACTIVE, at.ToUniversalTime(), quotas);
    }

    private async Task<TenantSubscription> LoadActiveSubscriptionAsync(Guid tenantId, DateTimeOffset at, CancellationToken ct) => CurrentSubscriptionResolver.Resolve(await reader.SubscriptionsAsync(tenantId, ct), at) ?? throw new ConflictException("Tenant has no ACTIVE subscription for entitlement resolution.");
}
