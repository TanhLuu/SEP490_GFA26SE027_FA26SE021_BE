using BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipt;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipts;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.FinancialLifecycle.Queries;

// FN-052-03 View issued receipts
public sealed class ReceiptQueriesTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _company = Guid.NewGuid();
    private readonly Ledger _ledger = new();

    private Receipt PaidWithReceipt()
    {
        var invoice = _ledger.Add(Make.Membership(_tenant, _company, status: InvoiceStatus.PAID));
        var receipt = new Receipt { ReceiptId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, PaymentTransactionId = Guid.NewGuid(), ReceiptNumber = "RC-0001", IssuedAt = TestData.T0 };
        _ledger.Receipts.Add(receipt);
        return receipt;
    }

    [Fact, UnitCase("FN-052-03", "UTCID01", "N", Pre = "Paid invoice of C1 with receipt RC-0001", Input = "owner of C1 opens the receipt", Return = "Receipt RC-0001")]
    public async Task FN052_03_UTCID01_OwnerOpensReceipt()
    {
        var receipt = await new ReceiptQueryHandler(_ledger, Who.Actor(Who.Owner(_company))).Handle(new ReceiptQuery(PaidWithReceipt().ReceiptId), default);

        Assert.Equal("RC-0001", receipt.ReceiptNumber);
    }

    [Fact, UnitCase("FN-052-03", "UTCID02", "N", Pre = "Paid invoice with 1 receipt", Input = "association admin lists the invoice's receipts", Return = "1 receipt")]
    public async Task FN052_03_UTCID02_AssociationListsReceipts() =>
        Assert.Single(await new ReceiptsQueryHandler(_ledger, Who.Actor(Who.Association(_tenant))).Handle(new ReceiptsQuery(PaidWithReceipt().InvoiceId), default));

    [Fact, UnitCase("FN-052-03", "UTCID03", "A", Pre = "Receipt belongs to company C1", Input = "owner of another company opens it", Return = "No data",
        Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public Task FN052_03_UTCID03_OtherCompanyIsForbidden() => Expect.Failure(
        () => new ReceiptQueryHandler(_ledger, Who.Actor(Who.Owner(Guid.NewGuid()))).Handle(new ReceiptQuery(PaidWithReceipt().ReceiptId), default), "PAYMENT_SCOPE_FORBIDDEN");
}
