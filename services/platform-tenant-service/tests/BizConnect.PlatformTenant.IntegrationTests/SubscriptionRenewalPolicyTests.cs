using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class SubscriptionRenewalPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 0, 0, 0, TimeSpan.Zero);
    private static TenantSubscription Current()
    {
        var term = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, Now);
        term.ConfirmVerifiedPayment(Guid.NewGuid(), Now);
        term.Activate(Now, BillingPeriod.MONTHLY);
        return term;
    }
    [Fact]
    public void Deadline_applies_to_initial_and_future_terms_and_never_cancels_verified_money()
    {
        var initial = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, Now);
        var renewal = TenantSubscription.CreateNext(initial.TenantId, Guid.NewGuid(), BillingPeriod.MONTHLY, Now.AddMonths(1), Now, SubscriptionOperation.RENEW);
        foreach (var term in new[] { initial, renewal })
        {
            Assert.False(SubscriptionPaymentDeadline.CanCancel(term, Now.AddDays(14).AddTicks(-1)));
            Assert.True(SubscriptionPaymentDeadline.CanCancel(term, Now.AddDays(14)));
            term.ConfirmVerifiedPayment(Guid.NewGuid(), Now.AddDays(13));
            Assert.False(SubscriptionPaymentDeadline.CanCancel(term, Now.AddDays(15)));
        }
    }
    [Fact]
    public void Reminder_windows_and_replay_identity_are_independent()
    {
        var term = Current();
        Assert.Null(SubscriptionRenewalNotice.Days(term, [term], term.EndsAt.AddDays(-8)));
        Assert.Equal(7, SubscriptionRenewalNotice.Days(term, [term], term.EndsAt.AddDays(-7)));
        Assert.Equal(7, SubscriptionRenewalNotice.Days(term, [term], term.EndsAt.AddDays(-2)));
        Assert.Equal(1, SubscriptionRenewalNotice.Days(term, [term], term.EndsAt.AddDays(-1)));
        Assert.Null(SubscriptionRenewalNotice.Days(term, [term], term.EndsAt));
        Assert.Equal(SubscriptionRenewalNotice.Create(term, 7, Now).EventId, SubscriptionRenewalNotice.Create(term, 7, Now.AddHours(1)).EventId);
        Assert.NotEqual(SubscriptionRenewalNotice.Create(term, 7, Now).EventId, SubscriptionRenewalNotice.Create(term, 1, Now).EventId);
    }
    [Fact]
    public void Only_a_paid_following_term_suppresses_renewal_notices()
    {
        var term = Current();
        var next = TenantSubscription.CreateNext(term.TenantId, Guid.NewGuid(), BillingPeriod.MONTHLY, term.EndsAt, Now, SubscriptionOperation.RENEW);
        Assert.Equal(7, SubscriptionRenewalNotice.Days(term, [term, next], term.EndsAt.AddDays(-7)));
        next.ConfirmVerifiedPayment(Guid.NewGuid(), Now);
        Assert.Null(SubscriptionRenewalNotice.Days(term, [term, next], term.EndsAt.AddDays(-7)));
    }
    [Fact]
    public void Initial_cancellation_preserves_history_and_permits_a_new_plan_selection()
    {
        var account = Guid.NewGuid(); var first = Guid.NewGuid(); var second = Guid.NewGuid();
        var registration = AssociationRegistration.CreatePendingAssignment(account, "Association", null, "a@example.test", null, null, "Admin", "a@example.test", null, Now);
        registration.EstablishBySuperAdmin(Guid.NewGuid(), Guid.NewGuid(), Now);
        registration.SelectInitialPlan(first, account, Now);
        registration.ClearInitialPlan(first, Now.AddDays(14));
        Assert.Null(registration.RequestedPlanVersionId);
        Assert.Equal(Now.AddDays(14), registration.History.Last().ChangedAt);
        registration.SelectInitialPlan(second, account, Now.AddDays(14));
        Assert.Equal(second, registration.RequestedPlanVersionId);
        Assert.Equal(5, registration.History.Count);
    }
    [Theory]
    [InlineData(0)] [InlineData(999)] [InlineData(1000.5)] [InlineData(50000001)]
    public void Plan_price_is_rejected_before_catalog_persistence(decimal amount)
    {
        var failure = Assert.Throws<ApplicationValidationException>(() => ImplementedCatalog.ValidatePrice(amount));
        Assert.Equal("PLAN_PRICE_OUT_OF_RANGE", failure.Code);
    }
    [Theory]
    [InlineData(1000)] [InlineData(50000000)]
    public void Boundary_prices_are_payable(decimal amount) => ImplementedCatalog.ValidatePrice(amount);
}
