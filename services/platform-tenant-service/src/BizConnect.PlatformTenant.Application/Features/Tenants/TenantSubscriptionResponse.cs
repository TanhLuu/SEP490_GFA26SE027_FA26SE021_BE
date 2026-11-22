using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public sealed record TenantSubscriptionResponse(Guid SubscriptionId, Guid PlanVersionId, TenantSubscriptionStatus Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt, Guid? BillingInvoiceId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version);
