using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
// Read-only operational state; an ESTABLISHED allocation does not mean the tenant is ACTIVE.
public sealed record AssociationActivationResponse(Guid TenantId, TenantStatus TenantStatus, TenantSubscriptionStatus? InitialSubscriptionStatus);
