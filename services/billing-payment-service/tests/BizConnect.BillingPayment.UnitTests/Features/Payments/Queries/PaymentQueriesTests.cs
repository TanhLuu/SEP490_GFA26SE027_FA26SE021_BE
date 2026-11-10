using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Payments.Queries.CheckoutSummary;
using BizConnect.BillingPayment.Application.Features.Payments.Queries.Get;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Queries;

public sealed class PaymentQueriesTests
{
    private readonly PaymentWorld _w = new();

    private Task<InvoiceCheckoutSummary> Summary(BillingIdentity who, Guid invoice) =>
        new CheckoutSummaryQueryHandler(_w.Settlement(), Who.Actor(who), _w.Clock).Handle(new CheckoutSummaryQuery(invoice), default);

    [Fact]
    public Task SuperAdmin_cannot_read_payment_details_of_a_business_invoice() =>
        Expect.Failure(() => Summary(Who.SuperAdmin(), _w.MemberInvoice().InvoiceId), "PAYMENT_SCOPE_FORBIDDEN");

    // FN-052-02 View invoice and transaction details
    [Fact, UnitCase("FN-052-02", "UTCID05", "N", Pre = "Business owner of C1; unpaid invoice 500,000", Input = "checkout summary", Return = "Remaining 500,000")]
    public async Task FN052_02_UTCID05_CheckoutSummaryShowsRemaining() =>
        Assert.Equal(500000m, (await Summary(Who.Owner(_w.Company), _w.MemberInvoice().InvoiceId)).RemainingAmount);

    [Fact, UnitCase("FN-052-02", "UTCID06", "A", Pre = "Owner of another company", Input = "checkout summary of C1's invoice", Return = "No data",
        Exception = "BillingException 403 PAYMENT_SCOPE_FORBIDDEN")]
    public Task FN052_02_UTCID06_OtherCompanyIsForbidden() =>
        Expect.Failure(() => Summary(Who.Owner(Guid.NewGuid()), _w.MemberInvoice().InvoiceId), "PAYMENT_SCOPE_FORBIDDEN");

    // FN-053-02 Look up, refresh and reconcile payment
    [Fact, UnitCase("FN-053-02", "UTCID06", "N", Pre = "PENDING checkout on a platform invoice 2,000,000", Input = "association admin (payer) reads payment status",
        Return = "Intent PENDING; remaining 2,000,000")]
    public async Task FN053_02_UTCID06_PayerReadsPaymentStatus()
    {
        var (_, intent) = _w.PlatformCheckout();

        var view = await new GetQueryHandler(_w.Settlement(), _w.Ledger, Who.Actor(Who.Association(_w.Tenant)), _w.Clock).Handle(new GetQuery(intent.PaymentIntentId), default);

        Assert.Equal(PaymentIntentStatus.PENDING, view.Intent.Status);
        Assert.Equal(2000000m, view.Invoice.RemainingAmount);
    }
}
