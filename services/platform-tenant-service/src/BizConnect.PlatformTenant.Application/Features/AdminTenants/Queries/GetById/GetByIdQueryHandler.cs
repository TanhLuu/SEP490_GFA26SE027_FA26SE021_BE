using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AdminTenants.TenantOnboardingRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Queries.GetById;
public sealed class GetByIdQueryHandler(ITenantStore repository, TimeProvider timeProvider) : IRequestHandler<GetByIdQuery, TenantDetailResponse>
{
    public async Task<TenantDetailResponse> Handle(GetByIdQuery message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        CancellationToken cancellationToken = token;
        var result = await repository.GetDetailsAsync(tenantId, cancellationToken) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var tenant = result.Tenant;
        return new TenantDetailResponse(tenant.TenantId, tenant.TenantCode, tenant.LegalName, tenant.Status, tenant.ProvisionedAt, tenant.ActivatedAt, tenant.ClosedAt, tenant.CreatedAt, tenant.UpdatedAt, tenant.Version, tenant.Profile is null ? null : MapProfile(tenant.Profile), tenant.Branding is null ? null : MapBranding(tenant.Branding), MapCurrentSubscription(tenant), result.SourceRegistrationId, tenant.StatusHistory.OrderBy(history => history.ChangedAt).Select(MapHistory).ToArray());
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
