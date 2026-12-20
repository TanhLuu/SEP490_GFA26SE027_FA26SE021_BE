using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.Create;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.Create;

/// <summary>
/// The payer opens a PayOS checkout for the full open amount, paid straight into the association's approved account.
/// An invoice has at most one open checkout, and nothing is reserved once the deadline has passed.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentLaunch> Pay(Invoice invoice, BillingIdentity? who = null, string? returnPath = null) =>
        new CreateCommandHandler(_w.Checkout(who ?? Who.Owner(_w.Company)))
            .Handle(new CreateCommand(invoice.InvoiceId, new CreatePaymentIntent(Guid.NewGuid(), ReturnPath: returnPath)), default);

    private async Task Refused(Invoice invoice, string code, BillingIdentity? who = null, string? returnPath = null)
    {
        await Expect.Failure(() => Pay(invoice, who, returnPath), code);
        // No order is reserved locally or created at PayOS.
        Assert.DoesNotContain(_w.Ledger.Intents.Values, i => i.InvoiceId == invoice.InvoiceId && i.Status == PaymentIntentStatus.CREATED);
        Assert.Empty(_w.PayOs.Created);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OpensCheckoutIntoTheAssociationsAccount()
    {
        var account = _w.Receiving();
        var invoice = _w.MemberInvoice();

        var launch = await Pay(invoice);

        Assert.StartsWith("https://pay.payos.vn/web/", launch.PayUrl);
        Assert.Equal((PaymentIntentStatus.PENDING, 500000m), (launch.Intent.Status, launch.Intent.RequestedAmount));
        Assert.Equal(500000L, Assert.Single(_w.PayOs.Created).Amount);
        var intent = Assert.Single(_w.Ledger.Intents.Values);
        Assert.Equal((account.PayoutAccountId, "MERCHANT-T1"), (intent.PayoutAccountId, intent.DestinationReferenceSnapshot));
        // The checkout expires with the invoice deadline.
        Assert.Equal(invoice.DueAt, intent.ExpiresAt);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OpenCheckoutIsHandedBackInsteadOfASecondOrder()
    {
        _w.Receiving();
        var invoice = _w.MemberInvoice();
        var open = _w.Attempt(invoice);
        open.CheckoutUrl = "https://pay.payos.vn/web/123456";
        _w.PayOs.Query = o => Make.State(o, invoice.TotalAmount, "PENDING");

        var launch = await Pay(invoice);

        Assert.Equal((open.PaymentIntentId, open.CheckoutUrl), (launch.Intent.PaymentIntentId, launch.PayUrl));
        Assert.Single(_w.Ledger.Intents);
        Assert.Empty(_w.PayOs.Created);
    }

    [Trait("Type", "B")]
    [Fact]
    public Task DeadlineReachedClosesPayment()
    {
        _w.Receiving();
        // Boundary: a deadline equal to now is already past.
        return Refused(_w.MemberInvoice(due: TestData.T0), "PAYMENT_DEADLINE_EXPIRED");
    }

    [Trait("Type", "A")]
    [Fact]
    public Task PaidInvoiceIsNotPayableAgain()
    {
        _w.Receiving();
        return Refused(_w.MemberInvoice(status: InvoiceStatus.PAID), "INVOICE_NOT_PAYABLE");
    }

    [Trait("Type", "A")]
    [Fact]
    public Task AnotherCompanyCannotPay()
    {
        _w.Receiving();
        return Refused(_w.MemberInvoice(), "PAYMENT_SCOPE_FORBIDDEN", Who.Owner(Guid.NewGuid()));
    }
}
