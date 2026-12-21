using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Cancel;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Commands.Cancel;

/// <summary>
/// Platform Tenant cancels an unpaid subscription invoice of its own source. Every checkout must be confirmed closed
/// at PayOS first, so money sent at the last moment is never lost behind a voided invoice.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CancelCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentCancellationView> Cancel(Invoice invoice, Guid? subscription = null, BillingServiceActor? caller = null) =>
        new CancelCommandHandler(_w.Cancellation(null), caller ?? Services.Caller("platform-tenant-service", _w.Tenant, "billing.platform-subscription.cancel"))
            .Handle(new(_w.Tenant, subscription ?? invoice.SourceId, invoice.InvoiceId, new(Guid.NewGuid(), "Đổi sang gói khác")), default);

    private void NothingWritten(Invoice invoice)
    {
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        Assert.Empty(_w.Ledger.History);
        Assert.Equal(0, _w.Ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task UnpaidSubscriptionInvoiceIsVoided()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));

        var result = await Cancel(invoice);

        Assert.Equal((InvoiceStatus.VOID, InvoiceStatus.VOID), (result.Status, invoice.Status));
        Assert.Equal(("Đổi sang gói khác", ActorType.SYSTEM), (Assert.Single(_w.Ledger.History).Reason, _w.Ledger.History[0].ChangedByType));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CheckoutPaidAtPayOsKeepsTheInvoice()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF-LATE");

        await Expect.Failure(() => Cancel(invoice), "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");

        Assert.Equal(PaymentIntentStatus.PENDING, intent.Status);
        NothingWritten(invoice);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task InvoiceOfAnotherSubscriptionIsRefused()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));

        await Expect.Failure(() => Cancel(invoice, Guid.NewGuid()), "PLATFORM_PAYMENT_SOURCE_MISMATCH");

        NothingWritten(invoice);
    }
}
