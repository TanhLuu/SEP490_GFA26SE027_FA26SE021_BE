using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class SubscriptionLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2027, 10, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(SubscriptionOperation.RENEW)]
    [InlineData(SubscriptionOperation.CHANGE_PLAN)]
    public void NextTerm_PreservesCurrentAndWaitsForEffectiveTime(SubscriptionOperation operation)
    {
        var old = Active();
        var version = old.Version;
        var next = TenantSubscription.CreateNext(old.TenantId, Guid.NewGuid(), BillingPeriod.MONTHLY,
            old.EndsAt, Now, operation);
        Assert.NotEqual(old.SubscriptionId, next.SubscriptionId);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, next.Status);
        Assert.Equal(old.EndsAt, next.StartsAt);
        Assert.Equal(version, old.Version);
        next.ConfirmVerifiedPayment(Guid.NewGuid(), Now);
        Assert.Throws<DomainValidationException>(() => next.ActivateScheduled(Now));
        Assert.Same(old, CurrentSubscriptionResolver.Resolve([old, next], Now));
        Assert.True(old.FinishTerm(old.EndsAt));
        Assert.True(next.ActivateScheduled(next.StartsAt));
        Assert.Equal(TenantSubscriptionStatus.EXPIRED, old.Status);
        Assert.Same(next, CurrentSubscriptionResolver.Resolve([old, next], next.StartsAt));
        Assert.False(next.ActivateScheduled(next.StartsAt));
        Assert.Equal(Now.AddMonths(2), next.EndsAt);
    }

    [Fact]
    public void CancelAtEnd_PreservesUsabilityUntilExclusiveBoundary()
    {
        var term = Active();
        Assert.True(term.CancelAtEnd("No longer needed", Now));
        Assert.False(term.CancelAtEnd("Retry", Now));
        Assert.True(term.IsCurrentAt(term.EndsAt.AddTicks(-1)));
        Assert.False(term.IsCurrentAt(term.EndsAt));
        Assert.Null(term.CancelledAt);
        term.FinishTerm(term.EndsAt);
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, term.Status);
        Assert.Equal(term.EndsAt, term.CancelledAt);
        Assert.Equal("No longer needed", term.CancellationReason);
    }

    [Fact]
    public void CancelPending_DoesNotDeleteInvoiceOrPeriod()
    {
        var term = TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY,
            Now.AddMonths(1), Now, SubscriptionOperation.RENEW);
        var invoice = Guid.NewGuid();
        term.ConfirmVerifiedPayment(invoice, Now);
        term.CancelAtEnd("Wrong selection", Now);
        Assert.Equal(invoice, term.BillingInvoiceId);
        Assert.Equal(Now.AddMonths(1), term.StartsAt);
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, term.Status);
        Assert.Throws<DomainValidationException>(() => term.ActivateScheduled(term.StartsAt));
    }

    [Fact]
    public void CurrentResolver_RejectsAmbiguousActiveTerms()
    {
        Assert.Throws<ConflictException>(() => CurrentSubscriptionResolver.Resolve([Active(), Active()], Now));
        Assert.Null(CurrentSubscriptionResolver.Resolve([Active()], Now.AddMonths(1)));
    }

    [Fact]
    public void LateTransition_DoesNotMovePlannedDatesOrActivateAnEntirelyMissedTerm()
    {
        var next = TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY,
            Now.AddMonths(1), Now, SubscriptionOperation.RENEW);
        next.ConfirmVerifiedPayment(Guid.NewGuid(), Now);
        Assert.Throws<DomainValidationException>(() => next.ActivateScheduled(next.EndsAt));
        next.FinishTerm(next.EndsAt);
        Assert.Equal(TenantSubscriptionStatus.EXPIRED, next.Status);
        Assert.Equal(Now.AddMonths(1), next.StartsAt);
    }

    [Fact]
    public void AutoRenewFalse_DoesNotDistinguishCancellationFromNaturalExpiry()
    {
        var natural = Active();
        var cancelled = Active();
        cancelled.CancelAtEnd("Explicit intent", Now);
        Assert.Equal(natural.Status, cancelled.Status);
        Assert.Equal(natural.StartsAt, cancelled.StartsAt);
        Assert.Equal(natural.EndsAt, cancelled.EndsAt);
        Assert.False(natural.AutoRenew);
        Assert.False(cancelled.AutoRenew);
        Assert.False(natural.CancelAtPeriodEnd);
        Assert.True(cancelled.CancelAtPeriodEnd);
        natural.FinishTerm(natural.EndsAt);
        cancelled.FinishTerm(cancelled.EndsAt);
        Assert.Equal(TenantSubscriptionStatus.EXPIRED, natural.Status);
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, cancelled.Status);
    }

    [Fact]
    public void PaidInitialTerm_CannotUseScheduledActivationOrPendingExpiry()
    {
        var initial = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, Now);
        initial.ConfirmVerifiedPayment(Guid.NewGuid(), Now);
        Assert.Equal(SubscriptionOperation.INITIAL, initial.Operation);
        Assert.Throws<DomainValidationException>(() => initial.ActivateScheduled(Now));
        Assert.Throws<DomainValidationException>(() => initial.FinishTerm(initial.EndsAt.AddDays(1)));
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, initial.Status);
        Assert.True(initial.Activate(Now, BillingPeriod.MONTHLY));
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, initial.Status);
    }

    private static TenantSubscription Active()
    {
        var term = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, Now);
        term.ConfirmVerifiedPayment(Guid.NewGuid(), Now);
        term.Activate(Now, BillingPeriod.MONTHLY);
        return term;
    }
}
