using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.InvoiceReceipt;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.FinancialLifecycle.Queries.InvoiceReceipt;

public sealed class InvoiceReceiptQueryHandlerTests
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

    [Fact]
    public async Task OwnerOpensReceipt()
    {
        var receipt = await Open(PaidWithReceipt(), Who.Owner(_w.Company));

        Assert.Equal("RC-0001", receipt.ReceiptNumber);
    }

    [Fact]
    public async Task OtherCompanyIsForbidden()
    {
        var error = await Assert.ThrowsAsync<BillingException>(() => Open(PaidWithReceipt(), Who.Owner(Guid.NewGuid())));

        Assert.Equal(403, error.Status);
    }
}
