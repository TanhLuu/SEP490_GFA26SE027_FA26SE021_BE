using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Domain;

// FN-016-03 Reconcile, activate immediately or cancel a term based on conditions
public sealed class SubscriptionRulesTests
{

    [Fact, UnitCase("FN-016-03", "UTCID01", "N", Pre = "Payment already bound to this invoice", Input = "Same verified payment again",
        Return = "No reactivation or version increase", Exception = "None")]
    public void FN016_03_UTCID01_SameVerifiedInvoiceDoesNotReactivateTerm()
    {
        var tenant = TestData.Tenant();
        var term = TestData.Term(tenant);
        var version = term.Version;

        Assert.False(term.ConfirmVerifiedPayment(term.BillingInvoiceId!.Value, TestData.Now));
        Assert.Equal(version, term.Version);
    }

    [Fact, UnitCase("FN-016-03", "UTCID11", "A", Pre = "Term already bound to a paid invoice", Input = "Different invoice id",
        Return = "Original binding retained", Exception = "DomainValidationException")]
    public void FN016_03_UTCID11_DifferentInvoiceCannotRebindPayment()
    {
        var term = TestData.Term(TestData.Tenant());
        var invoice = term.BillingInvoiceId;

        Assert.Throws<DomainValidationException>(() => term.ConfirmVerifiedPayment(Guid.NewGuid(), TestData.Now));
        Assert.Equal(invoice, term.BillingInvoiceId);
    }

    [Fact, UnitCase("FN-016-03", "UTCID21", "B", Pre = "Monthly platform term", Input = "Monthly term starting January 31 in leap year",
        Return = "February 29 at same local time", Exception = "None")]
    public void FN016_03_UTCID21_MonthlyTermPreservesVietnamLeapDay()
    {
        var start = DateTimeOffset.Parse("2028-01-31T01:00:00+07:00");

        Assert.Equal(DateTimeOffset.Parse("2028-02-29T01:00:00+07:00"), TenantSubscriptionRules.CalculateEndsAt(start, BillingPeriod.MONTHLY));
    }

    [Fact, UnitCase("FN-016-03", "UTCID09", "N", Pre = "ACTIVE term whose end time has passed", Input = "Finish term at its end",
        Return = "Term EXPIRED; a second call changes nothing", Exception = "None")]
    public void FN016_03_UTCID09_EndedActiveTermExpiresOnce()
    {
        var term = TestData.Term(TestData.Tenant());

        Assert.True(term.FinishTerm(term.EndsAt));
        Assert.Equal(TenantSubscriptionStatus.EXPIRED, term.Status);
        Assert.False(term.FinishTerm(term.EndsAt.AddDays(1)));
    }

    [Fact, UnitCase("FN-016-03", "UTCID20", "A", Pre = "ACTIVE term still running", Input = "Finish term before its end",
        Return = "Term stays ACTIVE", Exception = "DomainValidationException (term is not eligible to finish)")]
    public void FN016_03_UTCID20_RunningTermCannotFinishEarly()
    {
        var term = TestData.Term(TestData.Tenant());

        Assert.Throws<DomainValidationException>(() => term.FinishTerm(term.EndsAt.AddSeconds(-1)));
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, term.Status);
    }

    [Fact, UnitCase("FN-016-03", "UTCID10", "N", Pre = "Unpaid renewal (PENDING_PAYMENT, no invoice)", Input = "Cancel unpaid purchase twice",
        Return = "First call CANCELLED; replay returns false without a second version change", Exception = "None")]
    public void FN016_03_UTCID10_CancelUnpaidPurchaseIsIdempotent()
    {
        var term = TenantSubscriptionRules.CreateNext(TestData.TenantId, Guid.NewGuid(), BillingPeriod.YEARLY, TestData.Now.AddDays(30), TestData.Now, SubscriptionOperation.RENEW);

        Assert.True(term.CancelUnpaidPurchase(TestData.Now));
        var version = term.Version;

        Assert.False(term.CancelUnpaidPurchase(TestData.Now.AddMinutes(1)));
        Assert.Equal((TenantSubscriptionStatus.CANCELLED, version), (term.Status, term.Version));
    }
}
