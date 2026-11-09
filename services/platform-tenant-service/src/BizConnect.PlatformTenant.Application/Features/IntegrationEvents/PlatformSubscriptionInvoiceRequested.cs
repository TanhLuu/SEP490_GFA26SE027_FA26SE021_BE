

namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public sealed record PlatformSubscriptionInvoiceRequested(Guid EventId, Guid TenantId, Guid SubscriptionId, Guid PlanVersionId, decimal Amount, string BillingPeriod, string Operation, DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateTimeOffset OccurredAt, bool ActivateImmediately = false, DateTimeOffset? PaymentDueAt = null, string? PlanName = null);
