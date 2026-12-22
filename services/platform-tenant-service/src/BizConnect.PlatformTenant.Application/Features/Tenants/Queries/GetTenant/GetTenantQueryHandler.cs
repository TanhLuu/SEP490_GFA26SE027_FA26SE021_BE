using MediatR;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Application.Features.Tenants.TenantOnboardingRules;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenant;
public sealed class GetTenantQueryHandler(ITenantStore repository, TimeProvider timeProvider) : IRequestHandler<GetTenantQuery, TenantDetailResponse>
{
    public async Task<TenantDetailResponse> Handle(GetTenantQuery message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.TenantId;
        var result = await repository.GetDetailsAsync(tenantId, cancellationToken) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var tenant = result.Tenant;
        return new TenantDetailResponse(tenant.TenantId, tenant.TenantCode, tenant.LegalName, tenant.Status, tenant.ProvisionedAt, tenant.ActivatedAt, tenant.ClosedAt, tenant.CreatedAt, tenant.UpdatedAt, tenant.Version, tenant.Profile is null ? null : MapProfile(tenant.Profile), tenant.Branding is null ? null : MapBranding(tenant.Branding), MapCurrentSubscription(tenant), result.SourceRegistrationId, tenant.StatusHistory.OrderBy(history => history.ChangedAt).Select(MapHistory).ToArray(), tenant.TaxId, OnboardingProgressRules.Of(tenant.Status, result.Onboarding, timeProvider.GetUtcNow()));
    }

    private TenantSubscriptionResponse? MapCurrentSubscription(Tenant tenant)
    {
        var subscription = CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, timeProvider.GetUtcNow());
        // Preserve the onboarding DTO's initial pending subscription until the first activation.
        if (subscription is null && tenant.Status is TenantStatus.PENDING or TenantStatus.PROVISIONING)
            subscription = tenant.Subscriptions.SingleOrDefault(item => item.Operation == SubscriptionOperation.INITIAL && item.Status != TenantSubscriptionStatus.CANCELLED);
        return subscription is null ? null : MapSubscription(subscription);
    }
}
