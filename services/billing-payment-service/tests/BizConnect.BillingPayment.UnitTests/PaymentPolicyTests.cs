using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class PaymentPolicyTests
{
    /* Named assertion step retained by RiskWorkflows.cs. */
    internal void Collection_RequiresFullUnpaidInvoiceAndRejectsClosedFractionalAndUnsupportedAmounts()
    {
        var invoice = new Invoice { Status = InvoiceStatus.ISSUED, TotalAmount = 100000, PaidAmount = 0 };
        Assert.Equal(100000, PaymentRules.Payable(invoice));
        invoice.PaidAmount = 20000;
        Assert.Equal("INVOICE_NOT_PAYABLE", Assert.Throws<BillingException>(() => PaymentRules.Payable(invoice)).Code);
        invoice.PaidAmount = 0;
        foreach (var status in new[] { InvoiceStatus.DRAFT, InvoiceStatus.VOID, InvoiceStatus.PAID })
        { invoice.Status = status; Assert.Equal(409, Assert.Throws<BillingException>(() => PaymentRules.Payable(invoice)).Status); }
        invoice.Status = InvoiceStatus.ISSUED;
        foreach (var amount in new[] { 999m, 1000.01m, 50000001m })
        { invoice.TotalAmount = amount; invoice.PaidAmount = 0; Assert.Equal(422, Assert.Throws<BillingException>(() => PaymentRules.Payable(invoice)).Status); }
    }
    /* Named assertion step retained by RiskWorkflows.cs. */
    internal void PaymentAuthority_IsVerifiedPayerOrScopedReaderNeverCustomOrSpoofedTenant()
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
