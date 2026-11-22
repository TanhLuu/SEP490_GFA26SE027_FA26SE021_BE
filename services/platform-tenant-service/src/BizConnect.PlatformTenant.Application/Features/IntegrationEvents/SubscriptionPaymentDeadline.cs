using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public static class SubscriptionPaymentDeadline
{
    /// <summary>How long a new platform subscription invoice (and its PayOS link) stays payable.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(2);
    public static DateTimeOffset DueAt(DateTimeOffset requestedAt) => requestedAt.Add(Window);
    // Old immutable outbox requests issued before this field existed retain their original 14-day deadline.
    public static DateTimeOffset DueAt(PlatformSubscriptionInvoiceRequested source) => source.PaymentDueAt ?? source.OccurredAt.AddDays(14);
    public static bool CanCancel(TenantSubscription term, DateTimeOffset now, DateTimeOffset? dueAt = null) => term.Status == TenantSubscriptionStatus.PENDING_PAYMENT && term.BillingInvoiceId is null && (dueAt ?? DueAt(term.CreatedAt)) <= now;
}
