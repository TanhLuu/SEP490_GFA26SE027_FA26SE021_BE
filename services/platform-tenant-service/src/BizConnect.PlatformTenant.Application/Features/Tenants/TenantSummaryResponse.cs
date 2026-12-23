using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public sealed record TenantSummaryResponse(Guid TenantId, string TenantCode, string LegalName, TenantStatus Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version, TenantSubscriptionResponse? CurrentSubscription, DateTimeOffset? ActivatedAt = null, OnboardingProgress? Onboarding = null);
