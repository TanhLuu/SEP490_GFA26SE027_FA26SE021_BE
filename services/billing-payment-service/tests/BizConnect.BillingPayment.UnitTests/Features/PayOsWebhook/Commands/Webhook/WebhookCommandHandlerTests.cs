using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayOsWebhook.Commands.Webhook;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayOsWebhook.Commands.Webhook;

/// <summary>
/// A PayOS notification is trusted only with a valid signature for the checkout's merchant, and the payment is read back
/// from PayOS before it is applied. A replayed notification books nothing twice.
/// </summary>
[Trait("Scope", "Core")]
public sealed class WebhookCommandHandlerTests
{
    private readonly PaymentWorld _w = new();
    private static readonly string Signature = new('a', 64);
    private int _queries;

    // The platform checkout of PaymentWorld uses order code 123456.
    private Task Notify(string json = """{"orderCode":123456}""", string? signature = null) =>
        new WebhookCommandHandler(_w.Destinations(), _w.Settlement(), _w.Ledger, _w.PayOs)
            .Handle(new WebhookCommand(JsonDocument.Parse(json).RootElement, signature ?? Signature), default);

    private void PayOsReportsPaid() =>
        _w.PayOs.Query = o => { _queries++; return Make.State(o, 2000000m, "PAID", 2000000, "REF001"); };

    private void NothingBooked()
    {
        Assert.Equal(0, _queries);
        Assert.Empty(_w.Ledger.Transactions);
        Assert.Empty(_w.Ledger.Webhooks);
        Assert.Equal(0, _w.Ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task PaidNotificationSettlesTheInvoice()
    {
        var (invoice, intent) = _w.PlatformCheckout();
        PayOsReportsPaid();

        await Notify();

        Assert.Equal((InvoiceStatus.PAID, PaymentIntentStatus.SUCCEEDED), (invoice.Status, intent.Status));
        Assert.Single(_w.Ledger.Receipts);
        var webhook = Assert.Single(_w.Ledger.Webhooks);
        Assert.Equal((WebhookStatus.PROCESSED, true), (webhook.Status, webhook.SignatureValid));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ReplayedNotificationBooksNothingTwice()
    {
        var (invoice, _) = _w.PlatformCheckout();
        PayOsReportsPaid();
        await Notify();

        await Notify();

        Assert.Single(_w.Ledger.Transactions);
        Assert.Single(_w.Ledger.Receipts);
        Assert.Single(_w.Ledger.Webhooks);
        Assert.Equal(invoice.TotalAmount, invoice.PaidAmount);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task InvalidSignatureIsRejected()
    {
        var (invoice, _) = _w.PlatformCheckout();
        PayOsReportsPaid();
        _w.PayOs.Signed = false;

        var error = await Expect.Failure(() => Notify(), "PAYOS_WEBHOOK_SIGNATURE_INVALID");

        Assert.Equal(401, error.Status);
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        NothingBooked();
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NotificationForAnUnknownOrderIsIgnored()
    {
        _w.PlatformCheckout();
        PayOsReportsPaid();

        await Notify("""{"orderCode":999999}""");

        NothingBooked();
    }
}
