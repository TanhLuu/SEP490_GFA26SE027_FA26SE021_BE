using MediatR;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Application.Features.Tenants.TenantOnboardingRules;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenants;
public sealed class GetTenantsQueryHandler(ITenantStore repository, TimeProvider timeProvider) : IRequestHandler<GetTenantsQuery, PagedResponse<TenantSummaryResponse>>
{
    public async Task<PagedResponse<TenantSummaryResponse>> Handle(GetTenantsQuery message, CancellationToken cancellationToken)
    {
        int page = message.Page;
        int pageSize = message.PageSize;
        if (message.Statuses.Any(status => !Enum.IsDefined(status)))
        {
            throw new ApplicationValidationException("Status has an unsupported value.");
        }

        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new ApplicationValidationException("Page must be at least 1 and pageSize must be between 1 and 100.");
        }

        if (message.Search?.Length > 255) throw new ApplicationValidationException("Search cannot exceed 255 characters.");
        var result = await repository.GetPageAsync(message.Statuses, page, pageSize, cancellationToken, message.Search);
        return new PagedResponse<TenantSummaryResponse>(result.Items.Select(MapSummary).ToArray(), page, pageSize, result.TotalCount, (int)Math.Ceiling(result.TotalCount / (double)pageSize));
    }

    private TenantSummaryResponse MapSummary(TenantReadResult item) => MapSummary(item.Tenant, OnboardingProgressRules.Of(item.Tenant.Status, item.Onboarding, timeProvider.GetUtcNow()));
    private TenantSummaryResponse MapSummary(Tenant tenant, OnboardingProgress? onboarding) => new(tenant.TenantId, tenant.TenantCode, tenant.LegalName, tenant.Status, tenant.CreatedAt, tenant.UpdatedAt, tenant.Version, MapCurrentSubscription(tenant), tenant.ActivatedAt, onboarding);
    private TenantSubscriptionResponse? MapCurrentSubscription(Tenant tenant)
    {
        var subscription = CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, timeProvider.GetUtcNow());
        // Preserve the onboarding DTO's initial pending subscription until the first activation.
        if (subscription is null && tenant.Status is TenantStatus.PENDING or TenantStatus.PROVISIONING)
            subscription = tenant.Subscriptions.SingleOrDefault(item => item.Operation == SubscriptionOperation.INITIAL && item.Status != TenantSubscriptionStatus.CANCELLED);
        return subscription is null ? null : MapSubscription(subscription);
    }
}
