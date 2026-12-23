using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
// Read-only operational state; an ESTABLISHED allocation does not mean the tenant is ACTIVE.
// TaxId is the association's tax ID as the Super Admin entered it (read-only for the association).
public sealed record AssociationActivationResponse(Guid TenantId, TenantStatus TenantStatus, TenantSubscriptionStatus? InitialSubscriptionStatus, string? TaxId = null, OnboardingProgress? Onboarding = null);
