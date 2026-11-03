using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Domain;

// FN-016-03 Reconcile, activate immediately or cancel a term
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

    [Fact, UnitCase("FN-016-03", "UTCID02", "A", Pre = "Term already bound to a paid invoice", Input = "Different invoice id",
        Return = "Original binding retained", Exception = "DomainValidationException")]
    public void FN016_03_UTCID02_DifferentInvoiceCannotRebindPayment()
    {
        var term = TestData.Term(TestData.Tenant());
        var invoice = term.BillingInvoiceId;

        Assert.Throws<DomainValidationException>(() => term.ConfirmVerifiedPayment(Guid.NewGuid(), TestData.Now));
        Assert.Equal(invoice, term.BillingInvoiceId);
    }

    [Fact, UnitCase("FN-016-03", "UTCID03", "B", Pre = "Valid stored state", Input = "Monthly term starting January 31 in leap year",
        Return = "February 29 at same local time", Exception = "None")]
    public void FN016_03_UTCID03_MonthlyTermPreservesVietnamLeapDay()
    {
        var start = DateTimeOffset.Parse("2028-01-31T01:00:00+07:00");

        Assert.Equal(DateTimeOffset.Parse("2028-02-29T01:00:00+07:00"), TenantSubscriptionRules.CalculateEndsAt(start, BillingPeriod.MONTHLY));
    }
}
