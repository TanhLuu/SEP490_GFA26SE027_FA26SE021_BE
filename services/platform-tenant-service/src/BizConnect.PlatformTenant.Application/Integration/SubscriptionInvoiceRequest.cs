using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Integration;

public sealed record PlatformSubscriptionInvoiceRequested(
    Guid EventId, Guid TenantId, Guid SubscriptionId, Guid PlanVersionId,
    decimal Amount, string BillingPeriod, string Operation,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateTimeOffset OccurredAt,
    bool ActivateImmediately = false, DateTimeOffset? PaymentDueAt = null);

public static class SubscriptionInvoiceRequest
{
    public const string EventType = "platform.v1.PlatformSubscriptionInvoiceRequested";

    public static OutboxMessage Create(TenantSubscription subscription, PlanVersion plan, DateTimeOffset now,
        bool activateImmediately = false)
    {
        if (plan.PriceAmount != decimal.Truncate(plan.PriceAmount) || plan.PriceAmount is < 1000 or > 50_000_000)
            throw new BizConnect.PlatformTenant.Application.Common.ApplicationValidationException(
                "Số tiền gói phải là số nguyên từ 1.000 đến 50.000.000 đồng để thanh toán qua PayOS.");
        var eventId = Guid.NewGuid();
        var payload = new PlatformSubscriptionInvoiceRequested(eventId, subscription.TenantId,
            subscription.SubscriptionId, plan.PlanVersionId, plan.PriceAmount,
            plan.BillingPeriod.ToString(), subscription.Operation.ToString(), subscription.StartsAt,
            subscription.EndsAt, now, activateImmediately, SubscriptionPaymentDeadline.DueAt(now));
        return OutboxMessage.Create(eventId, EventType, "TenantSubscription", subscription.SubscriptionId,
            1, System.Text.Json.JsonSerializer.Serialize(payload,
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)), now);
    }
}
