using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Cancel;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Commands.Cancel;

public sealed class CancelCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentCancellationView> Cancel(Invoice invoice, Guid? subscription = null, string reason = "Đổi sang gói khác", BillingServiceActor? caller = null) =>
        new CancelCommandHandler(_w.Cancellation(null), caller ?? Services.Caller("platform-tenant-service", _w.Tenant, "billing.platform-subscription.cancel"))
            .Handle(new(_w.Tenant, subscription ?? invoice.SourceId, invoice.InvoiceId, new(Guid.NewGuid(), reason)), default);

    [Fact]
    public async Task UnpaidSubscriptionInvoiceIsVoided()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));

        Assert.Equal(InvoiceStatus.VOID, (await Cancel(invoice)).Status);
        Assert.Equal(InvoiceStatus.VOID, invoice.Status);
    }

    [Fact]
    public async Task OpenCheckoutIsCancelledAtPayOs()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PENDING");
        _w.PayOs.Cancel = o => Make.State(o, 2000000m, "CANCELLED");

        await Cancel(invoice);

        Assert.Equal((PaymentIntentStatus.CANCELLED, InvoiceStatus.VOID), (intent.Status, invoice.Status));
    }

    [Fact]
    public Task WrongSubscriptionIsRefused() =>
        Expect.Failure(() => Cancel(_w.Ledger.Add(Make.Platform(_w.Tenant)), Guid.NewGuid()), "PLATFORM_PAYMENT_SOURCE_MISMATCH");
}
