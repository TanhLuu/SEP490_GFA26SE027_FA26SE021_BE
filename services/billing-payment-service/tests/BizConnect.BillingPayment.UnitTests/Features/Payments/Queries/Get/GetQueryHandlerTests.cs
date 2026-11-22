using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Payments.Queries.Get;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Queries.Get;

public sealed class GetQueryHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentStatusView> Get(Guid intent, BillingIdentity who) =>
        new GetQueryHandler(_w.Settlement(), _w.Ledger, Who.Actor(who)).Handle(new(intent), default);

    [Fact]
    public async Task PayerSeesCheckoutAndRemainingAmount()
    {
        var invoice = _w.MemberInvoice();
        var intent = _w.Attempt(invoice);

        var view = await Get(intent.PaymentIntentId, Who.Owner(_w.Company));

        Assert.Equal((intent.PaymentIntentId, PaymentIntentStatus.PENDING), (view.Intent.PaymentIntentId, view.Intent.Status));
        Assert.Equal((invoice.InvoiceId, 500000m), (view.Invoice.InvoiceId, view.Invoice.RemainingAmount));
    }

    [Fact]
    public async Task VoidInvoiceHasNothingRemaining()
    {
        var intent = _w.Attempt(_w.MemberInvoice(status: InvoiceStatus.VOID), PaymentIntentStatus.CANCELLED);

        Assert.Equal(0m, (await Get(intent.PaymentIntentId, Who.Association(_w.Tenant))).Invoice.RemainingAmount);
    }
}
