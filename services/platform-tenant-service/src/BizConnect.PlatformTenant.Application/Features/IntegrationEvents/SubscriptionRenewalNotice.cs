using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public static class SubscriptionRenewalNotice
{
    public const string EventType = "platform.subscription.renewal_due.v1";
    public const string Topic = "PLATFORM_SUBSCRIPTION_RENEWAL_DUE";
    public static int? Days(TenantSubscription current, IEnumerable<TenantSubscription> terms, DateTimeOffset now)
    {
        if (!current.IsCurrentAt(now) || current.EndsAt > now.AddDays(7))
            return null;
        if (terms.Any(next => next.SubscriptionId != current.SubscriptionId && next.BillingInvoiceId != null && next.Status is TenantSubscriptionStatus.ACTIVE or TenantSubscriptionStatus.PENDING_PAYMENT && next.StartsAt <= current.EndsAt && next.EndsAt > current.EndsAt))
            return null;
        return current.EndsAt <= now.AddDays(1) ? 1 : 7;
    }

    public static OutboxMessage Create(TenantSubscription current, int days, DateTimeOffset now)
    {
        if (days is not (1 or 7))
            throw new ArgumentOutOfRangeException(nameof(days));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"platform-renewal:{current.SubscriptionId:D}:{days}"));
        var id = new Guid(hash.AsSpan(0, 16));
        return OutboxMessageRules.Create(id, EventType, $"SubscriptionRenewal{days}", current.SubscriptionId, 1, JsonSerializer.Serialize(new { current.TenantId, current.SubscriptionId, current.EndsAt, Days = days }), now);
    }
}
