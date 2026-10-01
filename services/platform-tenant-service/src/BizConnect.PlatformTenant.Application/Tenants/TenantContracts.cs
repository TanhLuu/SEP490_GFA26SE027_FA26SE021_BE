using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record TenantDefaults(string Timezone, string Locale);

public sealed record TenantProfileResponse(
    string DisplayName,
    string? ShortName,
    string? Description,
    string? WebsiteUrl,
    string? ContactEmail,
    string? ContactPhone,
    string? AddressText,
    DateTimeOffset UpdatedAt);

public sealed record TenantBrandingResponse(
    string? LogoObjectKey,
    string? FaviconObjectKey,
    string? PrimaryColor,
    string? SecondaryColor,
    DateTimeOffset UpdatedAt);

public sealed record TenantSubscriptionResponse(
    Guid SubscriptionId,
    Guid PlanVersionId,
    TenantSubscriptionStatus Status,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    bool AutoRenew,
    Guid? BillingInvoiceId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version);

public sealed record TenantStatusHistoryResponse(
    Guid HistoryId,
    TenantStatus? FromStatus,
    TenantStatus ToStatus,
    string? Reason,
    Guid? ChangedByAccountId,
    DateTimeOffset ChangedAt);

public sealed record TenantSummaryResponse(
    Guid TenantId,
    string TenantCode,
    string LegalName,
    TenantStatus Status,
    string Timezone,
    string Locale,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version,
    TenantSubscriptionResponse? CurrentSubscription);

public sealed record TenantDetailResponse(
    Guid TenantId,
    string TenantCode,
    string LegalName,
    TenantStatus Status,
    string Timezone,
    string Locale,
    DateTimeOffset? ProvisionedAt,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version,
    TenantProfileResponse? Profile,
    TenantBrandingResponse? Branding,
    TenantSubscriptionResponse? CurrentSubscription,
    Guid? SourceAssociationRegistrationId,
    IReadOnlyCollection<TenantStatusHistoryResponse> StatusHistory);

public sealed record AssociationRegistrationApprovalResponse(
    Guid AssociationRegistrationId,
    AssociationRegistrationStatus RegistrationStatus,
    DateTimeOffset ApprovedAt,
    TenantSummaryResponse Tenant,
    TenantSubscriptionResponse Subscription);
