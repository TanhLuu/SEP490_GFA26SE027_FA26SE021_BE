using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.InvoiceReceipt;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.FinancialLifecycle.Queries;

// FN-052-03 View receipts of a paid invoice
public sealed class InvoiceReceiptTests
{
    private readonly PaymentWorld _w = new();

    private Invoice PaidWithReceipt()
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.PAID);
        _w.Ledger.Receipts.Add(new Receipt { ReceiptId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, PaymentTransactionId = Guid.NewGuid(), ReceiptNumber = "RC-0001", IssuedAt = TestData.T0 });
        return invoice;
    }

    private Task<ReceiptView> Open(Invoice invoice, BillingIdentity who) =>
        new InvoiceReceiptQueryHandler(_w.Ledger, _w.Ledger, Who.Actor(who)).Handle(new InvoiceReceiptQuery(invoice.InvoiceId), default);

    [Fact, UnitCase("FN-052-03", "UTCID01", "N", Pre = "PAID membership invoice of C1 with its receipt", Input = "owner of C1 opens the receipt", Return = "Receipt RC-0001")]
    public async Task FN052_03_UTCID01_OwnerOpensReceipt()
    {
        var receipt = await Open(PaidWithReceipt(), Who.Owner(_w.Company));

        Assert.Equal("RC-0001", receipt.ReceiptNumber);
    }

    [Fact, UnitCase("FN-052-03", "UTCID02", "N", Pre = "PAID membership invoice paid to T1", Input = "association admin of T1 opens the receipt", Return = "Receipt RC-0001")]
    public async Task FN052_03_UTCID02_AssociationOpensReceipt()
    {
        var receipt = await Open(PaidWithReceipt(), Who.Association(_w.Tenant));

        Assert.Equal("RC-0001", receipt.ReceiptNumber);
    }

    [Fact, UnitCase("FN-052-03", "UTCID03", "A", Pre = "PAID invoice of C1", Input = "owner of another company", Return = "No receipt", Exception = "BillingException 403")]
    public async Task FN052_03_UTCID03_OtherCompanyIsForbidden()
    {
        var error = await Assert.ThrowsAsync<BillingException>(() => Open(PaidWithReceipt(), Who.Owner(Guid.NewGuid())));

        Assert.Equal(403, error.Status);
    }
}
