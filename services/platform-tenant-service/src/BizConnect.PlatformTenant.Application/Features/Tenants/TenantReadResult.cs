using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public sealed record TenantReadResult(Tenant Tenant, Guid? SourceRegistrationId, OnboardingFacts? Onboarding = null);
