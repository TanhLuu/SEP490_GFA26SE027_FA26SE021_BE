using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public sealed record TenantDetailResponse(Guid TenantId, string TenantCode, string LegalName, TenantStatus Status, DateTimeOffset? ProvisionedAt, DateTimeOffset? ActivatedAt, DateTimeOffset? ClosedAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version, TenantProfileResponse? Profile, TenantBrandingResponse? Branding, TenantSubscriptionResponse? CurrentSubscription, Guid? SourceAssociationRegistrationId, IReadOnlyCollection<TenantStatusHistoryResponse> StatusHistory, string? TaxId = null, OnboardingProgress? Onboarding = null);
