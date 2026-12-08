using System.Text.Json;
using BizConnect.BillingPayment.Application.Features.PayOsWebhook.Commands.Webhook;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayOsWebhook.Commands.Webhook;

public sealed class WebhookCommandHandlerTests
{
    private readonly PaymentWorld _w = new();
    private static readonly string Signature = new('a', 64);

    private Task Notify(string json, string? signature = null) =>
        new WebhookCommandHandler(_w.Destinations(), _w.Settlement(), _w.Ledger, _w.PayOs)
            .Handle(new WebhookCommand(JsonDocument.Parse(json).RootElement, signature ?? Signature), default);

    [Fact]
    public async Task ReplayKeepsOneTransaction()
    {
        var (invoice, _) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF001");
        await Notify("""{"orderCode":123456}""");
        await Notify("""{"orderCode":123456}""");
        Assert.Equal(invoice.InvoiceId, Assert.Single(_w.Ledger.Transactions).InvoiceId);
        Assert.Equal(invoice.TotalAmount, invoice.PaidAmount);
        Assert.Single(_w.Ledger.Receipts);
    }

    [Fact]
    public async Task PaidNotificationSettlesInvoice()
    {
        var (invoice, _) = _w.PlatformCheckout();
        _w.PayOs.Query = o => Make.State(o, 2000000m, "PAID", 2000000, "REF001");

        await Notify("""{"orderCode":123456}""");

        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
        Assert.Single(_w.Ledger.Receipts);
    }

    [Fact]
    public async Task InvalidSignatureIsRejected()
    {
        _w.PlatformCheckout();
        _w.PayOs.Signed = false;
        await Assert.ThrowsAnyAsync<Exception>(() => Notify("""{"orderCode":123456}"""));
        Assert.Empty(_w.Ledger.Transactions);
    }
}
