using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Integration;

public static class SubscriptionPaymentDeadline
{
    public const int Days = 14;
    public static DateTimeOffset DueAt(DateTimeOffset requestedAt) => requestedAt.AddDays(Days);
    public static bool CanCancel(TenantSubscription term, DateTimeOffset now) =>
        term.Status == TenantSubscriptionStatus.PENDING_PAYMENT && term.BillingInvoiceId is null && DueAt(term.CreatedAt) <= now;
}
