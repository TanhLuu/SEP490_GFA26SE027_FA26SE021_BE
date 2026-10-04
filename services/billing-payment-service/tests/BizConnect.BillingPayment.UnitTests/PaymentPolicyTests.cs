using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class PaymentPolicyTests
{
    /* Named assertion step retained by RiskWorkflows.cs. */
    public void Collection_UsesRemainingVndAndRejectsClosedFractionalAndUnsupportedAmounts()
    {
        var invoice = new Invoice { Status = InvoiceStatus.PARTIALLY_PAID, TotalAmount = 100000, PaidAmount = 20000, Currency = "VND" };
        Assert.Equal(80000, PaymentRules.Payable(invoice));
        foreach (var status in new[] { InvoiceStatus.DRAFT, InvoiceStatus.VOID, InvoiceStatus.PAID, InvoiceStatus.REFUNDED })
        { invoice.Status = status; Assert.Equal(409, Assert.Throws<BillingException>(() => PaymentRules.Payable(invoice)).Status); }
        invoice.Status = InvoiceStatus.ISSUED;
        foreach (var (amount, currency) in new[] { (999m, "VND"), (1000.01m, "VND"), (50000001m, "VND"), (1000m, "USD") })
        { invoice.TotalAmount = amount; invoice.PaidAmount = 0; invoice.Currency = currency; Assert.Equal(422, Assert.Throws<BillingException>(() => PaymentRules.Payable(invoice)).Status); }
        Assert.True(PaymentRules.Succeeded(0)); Assert.True(PaymentRules.Succeeded(9000)); Assert.True(PaymentRules.FinalFailure(1006));
        Assert.False(PaymentRules.Succeeded(1000)); Assert.False(PaymentRules.FinalFailure(7000)); Assert.False(PaymentRules.FinalFailure(42));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */
    public void PaymentAuthority_IsVerifiedPayerOrScopedReaderNeverCustomOrSpoofedTenant()
    {
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        var invoice = new Invoice { PayerType = PayerType.COMPANY, PayerId = company, TenantId = tenant };
        var owner = new BillingIdentity(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", company);
        PaymentRules.Access(owner, invoice, true);
        foreach (var identity in new[] { owner with { ScopeId = Guid.NewGuid() }, owner with { RoleKind = "CUSTOM" },
            owner with { ScopeType = "TENANT" }, owner with { RoleCode = "ASSOCIATION_ADMIN" } })
            Assert.Equal(403, Assert.Throws<BillingException>(() => PaymentRules.Access(identity, invoice, true)).Status);
        var aa = new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant);
        PaymentRules.Access(aa, invoice, false);
        Assert.Throws<BillingException>(() => PaymentRules.Access(aa, invoice, true));
        invoice.PayerType = PayerType.TENANT; invoice.PayerId = tenant; PaymentRules.Access(aa, invoice, true);
        Assert.Equal(401, Assert.Throws<BillingException>(() => PaymentRules.Access(null, invoice, true)).Status);
    }
}
