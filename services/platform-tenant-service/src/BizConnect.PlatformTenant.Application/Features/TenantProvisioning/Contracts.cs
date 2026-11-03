using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
public sealed record VerifiedPaymentPersistenceResult(Tenant Tenant, TenantSubscription Subscription, bool WasDuplicateEvent, bool WasAlreadyHandled);
public sealed record TenantActivationPersistenceResult(Tenant Tenant, TenantSubscription Subscription, bool WasAlreadyActive);
