using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public static class SubscriptionImmediateChangeRules
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    // The immutable invoice request survives retries/cancellation; old requests without the optional instruction remain scheduled.
    public static HashSet<Guid> Instructions(IReadOnlyList<SubscriptionInstructionRow> rows)
    {
        var result = new HashSet<Guid>();
        foreach (var row in rows)
        {
            var source = JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(row.Message.Payload, Json) ?? throw new ConflictException("Thiếu nội dung yêu cầu đổi gói.");
            if (source.EventId != row.Message.EventId || source.SubscriptionId != row.Message.AggregateId || row.Message.PayloadVersion != 1 || source.TenantId != row.TenantId || source.PlanVersionId != row.PlanVersionId || source.Operation != row.Operation.ToString())
                throw new ConflictException("Yêu cầu đổi gói không khớp nguồn thanh toán.");
            if (source.ActivateImmediately && source.Operation == nameof(SubscriptionOperation.CHANGE_PLAN))
                result.Add(source.SubscriptionId);
        }

        return result;
    }

    // Caller owns the tenant row lock and transaction. No remote call occurs between the two state changes.
    public static bool Apply(Tenant tenant, TenantSubscription next, DateTimeOffset now, bool allowPaidRenewal = false)
    {
        if (tenant.Status != TenantStatus.ACTIVE)
            throw new ConflictException("Hiệp hội phải đang hoạt động để đổi gói ngay.");
        // Automatic payment/worker calls may only activate CHANGE_PLAN. An already-paid renewal
        // can replace the current term only through the explicit, consent-checked activate-now API.
        var allowedOperation = next.Operation == SubscriptionOperation.CHANGE_PLAN || (allowPaidRenewal && next.Operation == SubscriptionOperation.RENEW);
        if (next.TenantId != tenant.TenantId || !allowedOperation || next.BillingInvoiceId is null)
            throw new ConflictException("Chỉ áp dụng ngay kỳ đổi gói hoặc gia hạn đã xác nhận thanh toán của hiệp hội.");
        if (next.Status == TenantSubscriptionStatus.ACTIVE)
            return false;
        if (next.Status != TenantSubscriptionStatus.PENDING_PAYMENT)
            throw new ConflictException("Kỳ đã thanh toán không còn chờ áp dụng.");
        var current = CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, now);
        var end = TenantSubscription.CalculateEndsAt(now, next.PlanVersion.BillingPeriod);
        if (tenant.Subscriptions.Any(s => s.SubscriptionId != current?.SubscriptionId && s.SubscriptionId != next.SubscriptionId && s.Status == TenantSubscriptionStatus.ACTIVE && s.StartsAt < end && s.EndsAt > now))
            throw new ConflictException("Kỳ đổi gói sẽ trùng với một kỳ đã có hiệu lực.");
        current?.EndForReplacement(now);
        return next.ActivatePaidReplacement(now, next.PlanVersion.BillingPeriod);
    }
}
