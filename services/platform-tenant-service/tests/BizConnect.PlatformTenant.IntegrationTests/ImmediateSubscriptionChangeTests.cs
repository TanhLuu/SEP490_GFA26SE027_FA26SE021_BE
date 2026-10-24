using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class ImmediateSubscriptionChangeTests
{
    [Fact]
    public void Only_verified_change_can_replace_current_term_and_retry_preserves_full_new_period()
    {
        var created = new DateTimeOffset(2026, 10, 24, 9, 0, 0, TimeSpan.Zero);
        var paidAt = created.AddDays(2);
        var tenant = Guid.NewGuid();
        var old = TenantSubscription.CreateInitial(tenant, Guid.NewGuid(), BillingPeriod.YEARLY, created);
        old.ConfirmVerifiedPayment(Guid.NewGuid(), created); old.Activate(created, BillingPeriod.YEARLY);
        Assert.Throws<DomainValidationException>(() => old.CancelUnpaidPurchase(created));
        var originalEnd = old.EndsAt;
        var next = TenantSubscription.CreateNext(tenant, Guid.NewGuid(), BillingPeriod.MONTHLY, created, created, SubscriptionOperation.CHANGE_PLAN);
        Assert.Throws<DomainValidationException>(() => next.ActivatePaidReplacement(paidAt, BillingPeriod.MONTHLY));
        Assert.True(old.IsCurrentAt(paidAt));
        next.ConfirmVerifiedPayment(Guid.NewGuid(), paidAt);
        old.EndForReplacement(paidAt);
        Assert.True(next.ActivatePaidReplacement(paidAt, BillingPeriod.MONTHLY));
        Assert.False(old.IsCurrentAt(paidAt)); Assert.True(next.IsCurrentAt(paidAt));
        Assert.Equal(originalEnd, old.EndsAt); Assert.Equal(paidAt, old.CancelledAt);
        Assert.Equal(paidAt, next.StartsAt);
        Assert.Equal(TenantSubscription.CalculateEndsAt(paidAt, BillingPeriod.MONTHLY), next.EndsAt);
        Assert.False(next.ActivatePaidReplacement(paidAt.AddDays(1), BillingPeriod.MONTHLY));
        Assert.Equal(paidAt, next.StartsAt);
    }

    [Fact]
    public void Renewal_keeps_its_schedule_unless_explicitly_applied_as_a_paid_replacement()
    {
        var now = new DateTimeOffset(2026, 10, 24, 9, 0, 0, TimeSpan.Zero);
        var renewal = TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, now.AddMonths(1), now, SubscriptionOperation.RENEW);
        Assert.Throws<DomainValidationException>(() => renewal.ActivatePaidReplacement(now, BillingPeriod.MONTHLY));
        renewal.ConfirmVerifiedPayment(Guid.NewGuid(), now);
        Assert.Throws<DomainValidationException>(() => renewal.CancelUnpaidPurchase(now));
        Assert.Throws<DomainValidationException>(() => renewal.ActivateScheduled(now));
        Assert.True(renewal.ActivateScheduled(renewal.StartsAt));
        Assert.Equal(now.AddMonths(1), renewal.StartsAt);

        var early = TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, now.AddMonths(1), now, SubscriptionOperation.RENEW);
        early.ConfirmVerifiedPayment(Guid.NewGuid(), now);
        Assert.True(early.ActivatePaidReplacement(now, BillingPeriod.MONTHLY));
        Assert.Equal(SubscriptionOperation.RENEW, early.Operation);
        Assert.Equal(now, early.StartsAt);
        Assert.Equal(TenantSubscription.CalculateEndsAt(now, BillingPeriod.MONTHLY), early.EndsAt);
        Assert.False(early.ActivatePaidReplacement(now.AddDays(1), BillingPeriod.MONTHLY));
        Assert.Equal(now, early.StartsAt);
    }
}
