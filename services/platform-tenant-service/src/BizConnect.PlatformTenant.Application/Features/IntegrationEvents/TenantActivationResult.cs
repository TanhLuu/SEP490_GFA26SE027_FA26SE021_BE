

namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public sealed record TenantActivationResult(Guid TenantId, Guid SubscriptionId, string TenantStatus, string SubscriptionStatus, DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateTimeOffset? ProvisionedAt, DateTimeOffset? ActivatedAt, bool WasAlreadyActive);
