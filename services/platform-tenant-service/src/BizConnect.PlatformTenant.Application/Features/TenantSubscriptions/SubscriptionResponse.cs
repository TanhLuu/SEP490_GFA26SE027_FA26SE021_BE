using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public sealed record SubscriptionResponse(Guid SubscriptionId, Guid TenantId, SubscriptionPlanResponse PlanVersion, TenantSubscriptionStatus Status, DateTimeOffset StartsAt, DateTimeOffset EndsAt, Guid? BillingInvoiceId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, SubscriptionOperation Operation, DateTimeOffset? CancelledAt, bool PaymentVerified, bool TenantOperational, bool ActivatesImmediatelyOnPayment = false);
