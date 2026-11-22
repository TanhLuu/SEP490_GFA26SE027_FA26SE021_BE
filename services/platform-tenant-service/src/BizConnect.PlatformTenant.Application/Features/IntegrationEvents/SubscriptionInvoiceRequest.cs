using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public static class SubscriptionInvoiceRequest
{
    public const string EventType = "platform.v1.PlatformSubscriptionInvoiceRequested";
    public static OutboxMessage Create(TenantSubscription subscription, PlanVersion plan, DateTimeOffset now, bool activateImmediately = false)
    {
        if (plan.PriceAmount != decimal.Truncate(plan.PriceAmount) || plan.PriceAmount is < 1000 or > 50_000_000)
            throw new ApplicationValidationException("Số tiền gói phải là số nguyên từ 1.000 đến 50.000.000 đồng để thanh toán qua PayOS.");
        var eventId = Guid.NewGuid();
        var payload = new PlatformSubscriptionInvoiceRequested(eventId, subscription.TenantId, subscription.SubscriptionId, plan.PlanVersionId, plan.PriceAmount, plan.BillingPeriod.ToString(), subscription.Operation.ToString(), subscription.StartsAt, subscription.EndsAt, now, activateImmediately, SubscriptionPaymentDeadline.DueAt(now), plan.Plan?.Name);
        return OutboxMessageRules.Create(eventId, EventType, "TenantSubscription", subscription.SubscriptionId, 1, JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)), now);
    }
}
