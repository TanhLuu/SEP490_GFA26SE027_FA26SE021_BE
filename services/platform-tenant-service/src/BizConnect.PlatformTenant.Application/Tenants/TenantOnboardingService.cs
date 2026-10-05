using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed class TenantOnboardingService(
    ITenantRepository repository,
    ICurrentAccount currentAccount,
    TenantDefaults defaults,
    TimeProvider timeProvider) : ITenantOnboardingService
{
    public async Task<AssociationRegistrationApprovalResponse> ApproveRegistrationAsync(
        Guid registrationId,
        CancellationToken cancellationToken)
    {
        var result = await repository.ApproveRegistrationAsync(
            registrationId,
            GetCurrentAccountId(),
            timeProvider.GetUtcNow(),
            defaults,
            cancellationToken);
        return new AssociationRegistrationApprovalResponse(
            result.Registration.AssociationRegistrationId,
            result.Registration.Status,
            result.Registration.ReviewedAt
                ?? throw new InvalidOperationException("Approved registration has no ReviewedAt."),
            MapSummary(result.Tenant),
            MapSubscription(result.Subscription));
    }

    public async Task<PagedResponse<TenantSummaryResponse>> GetTenantsAsync(
        TenantStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            throw new ApplicationValidationException("Status has an unsupported value.");
        }

        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new ApplicationValidationException(
                "Page must be at least 1 and pageSize must be between 1 and 100.");
        }

        var result = await repository.GetPageAsync(
            status,
            page,
            pageSize,
            cancellationToken);
        return new PagedResponse<TenantSummaryResponse>(
            result.Items.Select(item => MapSummary(item.Tenant)).ToArray(),
            page,
            pageSize,
            result.TotalCount,
            (int)Math.Ceiling(result.TotalCount / (double)pageSize));
    }

    public async Task<TenantDetailResponse> GetTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var result = await repository.GetDetailsAsync(tenantId, cancellationToken)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var tenant = result.Tenant;
        return new TenantDetailResponse(
            tenant.TenantId,
            tenant.TenantCode,
            tenant.LegalName,
            tenant.Status,
            tenant.Timezone,
            tenant.Locale,
            tenant.ProvisionedAt,
            tenant.ActivatedAt,
            tenant.ClosedAt,
            tenant.CreatedAt,
            tenant.UpdatedAt,
            tenant.Version,
            tenant.Profile is null ? null : MapProfile(tenant.Profile),
            tenant.Branding is null ? null : MapBranding(tenant.Branding),
            MapCurrentSubscription(tenant),
            result.SourceRegistrationId,
            tenant.StatusHistory
                .OrderBy(history => history.ChangedAt)
                .Select(MapHistory)
                .ToArray());
    }

    private Guid GetCurrentAccountId() =>
        currentAccount.AccountId
        ?? throw new ForbiddenException(
            "The authenticated principal does not contain a valid account ID.");

    private TenantSummaryResponse MapSummary(Tenant tenant) =>
        new(
            tenant.TenantId,
            tenant.TenantCode,
            tenant.LegalName,
            tenant.Status,
            tenant.Timezone,
            tenant.Locale,
            tenant.CreatedAt,
            tenant.UpdatedAt,
            tenant.Version,
            MapCurrentSubscription(tenant));

    private static TenantProfileResponse MapProfile(TenantProfile profile) =>
        new(
            profile.DisplayName,
            profile.ShortName,
            profile.Description,
            profile.WebsiteUrl,
            profile.ContactEmail,
            profile.ContactPhone,
            profile.AddressText,
            profile.UpdatedAt);

    private static TenantBrandingResponse MapBranding(TenantBranding branding) =>
        new(
            branding.LogoObjectKey,
            branding.FaviconObjectKey,
            branding.PrimaryColor,
            branding.SecondaryColor,
            branding.UpdatedAt);

    private TenantSubscriptionResponse? MapCurrentSubscription(Tenant tenant)
    {
        var subscription = CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, timeProvider.GetUtcNow());
        // Preserve the onboarding DTO's initial pending subscription until the first activation.
        if (subscription is null && tenant.Status is TenantStatus.PENDING or TenantStatus.PROVISIONING)
            subscription = tenant.Subscriptions.SingleOrDefault(item => item.Operation == SubscriptionOperation.INITIAL);
        return subscription is null ? null : MapSubscription(subscription);
    }

    private static TenantSubscriptionResponse MapSubscription(TenantSubscription subscription) =>
        new(
            subscription.SubscriptionId,
            subscription.PlanVersionId,
            subscription.Status,
            subscription.StartsAt,
            subscription.EndsAt,
            subscription.AutoRenew,
            subscription.BillingInvoiceId,
            subscription.CreatedAt,
            subscription.UpdatedAt,
            subscription.Version);

    private static TenantStatusHistoryResponse MapHistory(TenantStatusHistory history) =>
        new(
            history.HistoryId,
            history.FromStatus,
            history.ToStatus,
            history.Reason,
            history.ChangedByAccountId,
            history.ChangedAt);
}
