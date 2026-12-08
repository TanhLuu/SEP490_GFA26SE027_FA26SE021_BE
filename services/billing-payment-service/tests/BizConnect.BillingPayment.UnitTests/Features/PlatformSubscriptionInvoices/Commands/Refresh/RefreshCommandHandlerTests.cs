using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Refresh;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Commands.Refresh;

public sealed class RefreshCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentIntentView> Refresh(Guid subscription, Guid invoice, Guid intent, BillingServiceActor? caller = null) =>
        new RefreshCommandHandler(_w.Settlement(), _w.Ledger, caller ?? Services.Caller("platform-tenant-service", _w.Tenant, "billing.platform-subscription.pay"))
            .Handle(new(_w.Tenant, subscription, invoice, intent), default);

    [Fact]
    public async Task PaidCheckoutSettlesSubscriptionInvoice()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF-PLAT");

        var view = await Refresh(invoice.SourceId, invoice.InvoiceId, intent.PaymentIntentId);

        Assert.Equal(PaymentIntentStatus.SUCCEEDED, view.Status);
        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
    }

    [Fact]
    public Task CheckoutOfAnotherInvoiceIsRefused()
    {
        var (invoice, _) = _w.PlatformCheckout();
        var (_, otherIntent) = _w.PlatformCheckout();
        return Expect.Failure(() => Refresh(invoice.SourceId, invoice.InvoiceId, otherIntent.PaymentIntentId), "PLATFORM_PAYMENT_SOURCE_MISMATCH");
    }

    [Fact]
    public async Task PendingCheckoutDoesNotSettleInvoice()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PENDING");
        var view = await Refresh(invoice.SourceId, invoice.InvoiceId, intent.PaymentIntentId);
        Assert.Equal(PaymentIntentStatus.PENDING, view.Status);
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
    }
}
