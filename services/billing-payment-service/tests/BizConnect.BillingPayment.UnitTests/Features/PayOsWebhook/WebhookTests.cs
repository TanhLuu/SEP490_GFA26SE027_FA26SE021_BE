using System.Text.Json;
using BizConnect.BillingPayment.Application.Features.PayOsWebhook.Commands.Webhook;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayOsWebhook;

// FN-053-04 Receive PayOS payment notification (new)
public sealed class WebhookTests
{
    private readonly PaymentWorld _w = new();
    private static readonly string Signature = new('a', 64);

    private Task Notify(string json, string? signature = null) =>
        new WebhookCommandHandler(_w.Destinations(), _w.Settlement(), _w.Ledger, _w.PayOs, _w.Clock)
            .Handle(new WebhookCommand(JsonDocument.Parse(json).RootElement, signature ?? Signature), default);

    [Fact, UnitCase("FN-053-04", "UTCID05", "B", Pre = "Signed PayOS notification already settled", Input = "Same notification again", Return = "One transaction for the invoice; paid amount unchanged")]
    public async Task FN053_04_UTCID05_ReplayKeepsOneTransaction()
    {
        var (invoice, _) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF001");
        await Notify("""{"orderCode":123456}""");
        await Notify("""{"orderCode":123456}""");
        Assert.Equal(invoice.InvoiceId, Assert.Single(_w.Ledger.Transactions).InvoiceId);
        Assert.Equal(invoice.TotalAmount, invoice.PaidAmount);
        Assert.Single(_w.Ledger.Receipts);
    }

    [Fact, UnitCase("FN-053-04", "UTCID01", "N", Pre = "PENDING checkout order 123456; PayOS confirms PAID", Input = "signed notification for order 123456",
        Return = "Invoice PAID; receipt issued; notification recorded once")]
    public async Task FN053_04_UTCID01_PaidNotificationSettlesInvoice()
    {
        var (invoice, _) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF001");

        await Notify("""{"orderCode":123456}""");

        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
        Assert.Single(_w.Ledger.Receipts);
    }

    [Fact, UnitCase("FN-053-04", "UTCID02", "A", Pre = "Any", Input = "notification without orderCode", Return = "Rejected; nothing changes", Exception = "BillingException 400 INVALID_PAYOS_WEBHOOK")]
    public Task FN053_04_UTCID02_MalformedNotification() => Expect.Failure(() => Notify("""{"amount":1000}"""), "INVALID_PAYOS_WEBHOOK");

    [Fact, UnitCase("FN-053-04", "UTCID03", "A", Pre = "PENDING checkout order 123456", Input = "notification with an invalid signature", Return = "Rejected; invoice unchanged",
        Exception = "BillingException 401 PAYOS_WEBHOOK_SIGNATURE_INVALID")]
    public async Task FN053_04_UTCID03_ForgedNotification()
    {
        var (invoice, _) = _w.PlatformCheckout();
        _w.PayOs.Signed = false;

        await Expect.Failure(() => Notify("""{"orderCode":123456}"""), "PAYOS_WEBHOOK_SIGNATURE_INVALID");
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
    }

    [Fact, UnitCase("FN-053-04", "UTCID04", "B", Pre = "No checkout with order 999", Input = "signed notification for order 999", Return = "Acknowledged and ignored")]
    public async Task FN053_04_UTCID04_UnknownOrderIsIgnored()
    {
        await Notify("""{"orderCode":999}""");

        Assert.Empty(_w.Ledger.Transactions);
    }
}
