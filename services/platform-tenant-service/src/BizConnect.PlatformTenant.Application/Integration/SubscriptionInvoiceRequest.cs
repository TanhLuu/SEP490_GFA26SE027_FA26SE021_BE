using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Integration;

public sealed record PlatformSubscriptionInvoiceRequested(
    Guid EventId, Guid TenantId, Guid SubscriptionId, Guid PlanVersionId,
    decimal Amount, string Currency, string BillingPeriod, string Operation,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateTimeOffset OccurredAt);

public static class SubscriptionInvoiceRequest
{
    public const string EventType = "platform.v1.PlatformSubscriptionInvoiceRequested";

    public static OutboxMessage Create(TenantSubscription subscription, PlanVersion plan, DateTimeOffset now)
    {
        var eventId = Guid.NewGuid();
        var payload = new PlatformSubscriptionInvoiceRequested(eventId, subscription.TenantId,
            subscription.SubscriptionId, plan.PlanVersionId, plan.PriceAmount, plan.Currency,
            plan.BillingPeriod.ToString(), subscription.Operation.ToString(), subscription.StartsAt,
            subscription.EndsAt, now);
        return OutboxMessage.Create(eventId, EventType, "TenantSubscription", subscription.SubscriptionId,
            1, System.Text.Json.JsonSerializer.Serialize(payload,
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)), now);
    }
}
