using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSynchronizeKnown;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.PaymentSynchronizeKnown;

/// <summary>
/// The background sync settles a checkout PayOS reports paid, closes one that outlived the invoice deadline unpaid,
/// and backs off a checkout whose merchant cannot be reached so it does not starve the others.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PaymentSynchronizeKnownCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task Synchronize(Guid intent) =>
        new PaymentSynchronizeKnownCommandHandler(_w.Settlement(), _w.Ledger, _w.Clock).Handle(new(intent), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task PaidCheckoutIsSettled()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF-SYNC");

        await Synchronize(intent.PaymentIntentId);

        Assert.Equal((InvoiceStatus.PAID, PaymentIntentStatus.SUCCEEDED), (invoice.Status, intent.Status));
        Assert.Single(_w.Ledger.Transactions);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OverdueUnpaidCheckoutIsClosedAndTheInvoiceEnds()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        invoice.DueAt = TestData.T0.AddHours(-1);
        var cancelled = 0;
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PENDING");
        _w.PayOs.Cancel = o => { cancelled++; return Make.State(o, 2000000m, "CANCELLED"); };

        await Synchronize(intent.PaymentIntentId);

        Assert.Equal(1, cancelled);
        Assert.Equal((PaymentIntentStatus.CANCELLED, InvoiceStatus.VOID), (intent.Status, invoice.Status));
        Assert.Equal("PayOS confirmed closure of unpaid checkout", Assert.Single(_w.Ledger.History).Reason);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnreachableMerchantIsBackedOffAndTheErrorSurfaces()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        _w.PayOs.Query = _ => throw new HttpRequestException("merchant down");

        await Assert.ThrowsAsync<HttpRequestException>(() => Synchronize(intent.PaymentIntentId));

        // Only the retry time moves; the checkout and invoice keep their state.
        Assert.Equal((TestData.T0, PaymentIntentStatus.PENDING, InvoiceStatus.ISSUED), (intent.UpdatedAt, intent.Status, invoice.Status));
        Assert.Equal(1, _w.Ledger.Saves);
    }
}
