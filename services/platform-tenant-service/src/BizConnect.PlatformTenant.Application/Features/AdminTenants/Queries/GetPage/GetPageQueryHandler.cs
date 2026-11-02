using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AdminTenants.TenantOnboardingRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Queries.GetPage;
public sealed class GetPageQueryHandler(ITenantStore repository, TimeProvider timeProvider) : IRequestHandler<GetPageQuery, PagedResponse<TenantSummaryResponse>>
{
    public async Task<PagedResponse<TenantSummaryResponse>> Handle(GetPageQuery message, CancellationToken token)
    {
        TenantStatus? status = message.Status;
        int page = message.Page;
        int pageSize = message.PageSize;
        CancellationToken cancellationToken = token;
        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            throw new ApplicationValidationException("Status has an unsupported value.");
        }

        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new ApplicationValidationException("Page must be at least 1 and pageSize must be between 1 and 100.");
        }

        var result = await repository.GetPageAsync(status, page, pageSize, cancellationToken);
        return new PagedResponse<TenantSummaryResponse>(result.Items.Select(item => MapSummary(item.Tenant)).ToArray(), page, pageSize, result.TotalCount, (int)Math.Ceiling(result.TotalCount / (double)pageSize));
    }

    private TenantSummaryResponse MapSummary(Tenant tenant) => new(tenant.TenantId, tenant.TenantCode, tenant.LegalName, tenant.Status, tenant.CreatedAt, tenant.UpdatedAt, tenant.Version, MapCurrentSubscription(tenant));
    private TenantSubscriptionResponse? MapCurrentSubscription(Tenant tenant)
    {
        var subscription = CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, timeProvider.GetUtcNow());
        // Preserve the onboarding DTO's initial pending subscription until the first activation.
        if (subscription is null && tenant.Status is TenantStatus.PENDING or TenantStatus.PROVISIONING)
            subscription = tenant.Subscriptions.SingleOrDefault(item => item.Operation == SubscriptionOperation.INITIAL && item.Status != TenantSubscriptionStatus.CANCELLED);
        return subscription is null ? null : MapSubscription(subscription);
    }
}
