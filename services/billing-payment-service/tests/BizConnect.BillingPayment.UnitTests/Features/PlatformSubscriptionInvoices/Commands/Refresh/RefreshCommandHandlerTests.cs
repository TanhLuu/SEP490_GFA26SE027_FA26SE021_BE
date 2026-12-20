using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Refresh;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Commands.Refresh;

/// <summary>
/// Platform Tenant refreshes a checkout only through the subscription invoice it belongs to; PayOS's answer settles it.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RefreshCommandHandlerTests
{
    private readonly PaymentWorld _w = new();
    private int _queries;

    private Task<PaymentIntentView> Refresh(Guid subscription, Guid invoice, Guid intent) =>
        new RefreshCommandHandler(_w.Settlement(), _w.Ledger, Services.Caller("platform-tenant-service", _w.Tenant, "billing.platform-subscription.pay"))
            .Handle(new(_w.Tenant, subscription, invoice, intent), default);

    private void PayOsAnswers(string status, long paid = 0, string? reference = null) =>
        _w.PayOs.Query = o => { _queries++; return Make.State(o, 2000000m, status, paid, reference); };

    [Trait("Type", "N")]
    [Fact]
    public async Task PaidCheckoutSettlesTheSubscriptionInvoice()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        PayOsAnswers("PAID", 2000000, "REF-PLAT");

        var view = await Refresh(invoice.SourceId, invoice.InvoiceId, intent.PaymentIntentId);

        Assert.Equal((PaymentIntentStatus.SUCCEEDED, InvoiceStatus.PAID), (view.Status, invoice.Status));
        Assert.Single(_w.Ledger.Transactions);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task PendingCheckoutLeavesTheInvoiceOpen()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        PayOsAnswers("PENDING");

        var view = await Refresh(invoice.SourceId, invoice.InvoiceId, intent.PaymentIntentId);

        Assert.Equal((PaymentIntentStatus.PENDING, InvoiceStatus.ISSUED), (view.Status, invoice.Status));
        Assert.Empty(_w.Ledger.Transactions);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CheckoutOfAnotherInvoiceIsRefused()
    {
        var (invoice, _) = _w.PlatformCheckout();
        var (other, otherIntent) = _w.PlatformCheckout();
        PayOsAnswers("PAID", 2000000, "REF-PLAT");

        await Expect.Failure(() => Refresh(invoice.SourceId, invoice.InvoiceId, otherIntent.PaymentIntentId), "PLATFORM_PAYMENT_SOURCE_MISMATCH");

        Assert.Equal(0, _queries);
        Assert.Equal((InvoiceStatus.ISSUED, InvoiceStatus.ISSUED), (invoice.Status, other.Status));
    }
}
