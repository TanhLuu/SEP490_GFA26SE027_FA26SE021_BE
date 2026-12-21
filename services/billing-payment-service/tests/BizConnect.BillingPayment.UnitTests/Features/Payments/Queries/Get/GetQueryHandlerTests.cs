using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Payments.Queries.Get;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Queries.Get;

/// <summary>
/// Payment details are private to authorized accounts. Voided invoices have no collectible balance.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetQueryHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentStatusView> Get(Guid intent, BillingIdentity who) =>
        new GetQueryHandler(_w.Settlement(), _w.Ledger, Who.Actor(who)).Handle(new(intent), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task PayerSeesCheckoutAndRemainingAmount()
    {
        var invoice = _w.MemberInvoice();
        var intent = _w.Attempt(invoice);

        var view = await Get(intent.PaymentIntentId, Who.Owner(_w.Company));

        Assert.Equal((intent.PaymentIntentId, PaymentIntentStatus.PENDING), (view.Intent.PaymentIntentId, view.Intent.Status));
        Assert.Equal((invoice.InvoiceId, 500000m), (view.Invoice.InvoiceId, view.Invoice.RemainingAmount));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RemainingAmountExcludesMoneyAlreadyCollected()
    {
        var invoice = _w.MemberInvoice();
        invoice.PaidAmount = 125000m;
        var intent = _w.Attempt(invoice);

        var view = await Get(intent.PaymentIntentId, Who.Owner(_w.Company));

        Assert.Equal(375000m, view.Invoice.RemainingAmount);
        Assert.Empty(_w.Ledger.Transactions);
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NeitherSuperAdminNorAnotherCompanyMayReadBusinessPayment(bool superAdmin)
    {
        var intent = _w.Attempt(_w.MemberInvoice());
        var caller = superAdmin ? Who.SuperAdmin() : Who.Owner(Guid.NewGuid());

        await Expect.Failure(() => Get(intent.PaymentIntentId, caller), "PAYMENT_SCOPE_FORBIDDEN");

        Assert.Empty(_w.Ledger.Transactions);
    }
}
