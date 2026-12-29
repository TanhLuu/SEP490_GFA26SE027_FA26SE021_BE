using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.IntegrationTests.Common;
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests.Features.PayOsWebhook;

[Trait("Flow", "MF02")]
public sealed class PayOsWebhookTests(PostgreSqlFixture fixture) : BillingIntegrationTestBase(fixture)
{
    private const string Route = "/api/billing/payos/webhook";

    private async Task<(Invoice Invoice, PaymentIntent Intent, TestWebhook Payload)> ArrangePaymentAsync(
        long orderCode = 9001, long amount = 250000)
    {
        var tenant = Guid.NewGuid();
        var account = await SeedPayoutAccountAsync(tenant);
        var invoice = await SeedInvoiceAsync(tenant, amount);
        var intent = await SeedPaymentIntentAsync(invoice, account, orderCode);
        Factory.PayOsHandler.Paid(orderCode, amount, "TXN_" + orderCode, DateTimeOffset.UtcNow);
        return (invoice, intent, TestPayOsPayloads.Webhook(orderCode, amount, "TXN_" + orderCode));
    }

    [Fact]
    public async Task ValidSignature_SettlesInvoiceToPaid_IssuesSingleReceipt_AndRecordsOutboxMessage()
    {
        var (invoice, intent, payload) = await ArrangePaymentAsync();
        // Independently checked with Python hmac/hashlib; this fixed vector catches fixture drift.
        Assert.Equal("a73d12685a146a53f057725d20cb47e6e585a2cc2a80464893329359a87d7783", payload.Signature);

        using var response = await Client.PostAsJsonAsync(Route, payload);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertSettledOnceAsync(invoice, intent);
    }

    [Fact]
    public async Task InvalidSignature_RejectsWith401_DoesNotModifyInvoice()
    {
        var (invoice, intent, payload) = await ArrangePaymentAsync(9002, 150000);

        using var response = await Client.PostAsJsonAsync(Route, payload with { Signature = new string('0', 64) });

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized, "PAYOS_WEBHOOK_SIGNATURE_INVALID");
        Assert.Equal(0, Factory.PayOsHandler.RequestCount);
        await AssertUnchangedAsync(invoice, intent);
    }

    [Fact]
    public async Task TamperedSignedPayload_RejectsWith401_WithoutProviderQueryOrWrites()
    {
        var (invoice, intent, payload) = await ArrangePaymentAsync(9004);
        var changed = TestPayOsPayloads.Webhook(9004, 1, "TXN_9004");

        using var response = await Client.PostAsJsonAsync(Route, changed with { Signature = payload.Signature });

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized, "PAYOS_WEBHOOK_SIGNATURE_INVALID");
        Assert.Equal(0, Factory.PayOsHandler.RequestCount);
        await AssertUnchangedAsync(invoice, intent);
    }

    [Fact]
    public async Task InvalidProviderResponseSignature_RejectsWithoutSettlement()
    {
        var (invoice, intent, payload) = await ArrangePaymentAsync(9005);
        Factory.PayOsHandler.InvalidResponseSignature = true;

        using var response = await Client.PostAsJsonAsync(Route, payload);

        await AssertErrorAsync(response, HttpStatusCode.BadGateway, "PAYOS_RESPONSE_SIGNATURE_INVALID");
        Assert.Equal(1, Factory.PayOsHandler.RequestCount);
        await AssertUnchangedAsync(invoice, intent);
    }

    [Fact]
    public async Task DuplicateWebhook_ProcessedOnlyOnce_DoesNotDuplicateReceiptOrTransaction()
    {
        var (invoice, intent, payload) = await ArrangePaymentAsync(9003, 300000);

        using var first = await Client.PostAsJsonAsync(Route, payload);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var second = await Client.PostAsJsonAsync(Route, payload);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        await AssertSettledOnceAsync(invoice, intent);
    }

    [Fact]
    public async Task ConcurrentDuplicateWebhooks_SettleExactlyOnce()
    {
        var (invoice, intent, payload) = await ArrangePaymentAsync(9006);
        Factory.PayOsHandler.RequireConcurrentQueries(2);

        var responses = await Task.WhenAll(Client.PostAsJsonAsync(Route, payload), Client.PostAsJsonAsync(Route, payload));
        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
            await AssertSettledOnceAsync(invoice, intent);
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }

    [Fact]
    public async Task FailedCommit_RollsBackAllSettlementWrites_AndAllowsRetry()
    {
        var (invoice, intent, payload) = await ArrangePaymentAsync(9007);
        Factory.CommitFailure.FailSettlementCommit(invoice.InvoiceId);

        using var failed = await Client.PostAsJsonAsync(Route, payload);

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.True(Factory.CommitFailure.FailureInjected);
        await AssertUnchangedAsync(invoice, intent);

        using var retry = await Client.PostAsJsonAsync(Route, payload);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        await AssertSettledOnceAsync(invoice, intent);
    }

    private async Task AssertSettledOnceAsync(Invoice invoice, PaymentIntent intent)
    {
        using var dataScope = TenantData.ForSystem();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        var updated = await db.Invoices.SingleAsync(x => x.InvoiceId == invoice.InvoiceId);
        Assert.Equal(InvoiceStatus.PAID, updated.Status);
        Assert.Equal(invoice.TotalAmount, updated.PaidAmount);
        var payment = Assert.Single(await db.PaymentTransactions.Where(x => x.InvoiceId == invoice.InvoiceId).ToListAsync());
        Assert.Equal(PaymentTransactionStatus.SUCCEEDED, payment.Status);
        Assert.Equal(invoice.TotalAmount, payment.Amount);
        Assert.Equal("PAYOS-TXN_" + intent.ProviderReference, payment.ProviderTransactionId);
        var receipt = Assert.Single(await db.Receipts.Where(x => x.InvoiceId == invoice.InvoiceId).ToListAsync());
        Assert.Equal(payment.PaymentTransactionId, receipt.PaymentTransactionId);
        var savedIntent = await db.PaymentIntents.SingleAsync(x => x.PaymentIntentId == intent.PaymentIntentId);
        Assert.Equal(PaymentIntentStatus.SUCCEEDED, savedIntent.Status);
        Assert.Single(await db.PaymentWebhookEvents.ToListAsync());
        Assert.Single(await db.InvoiceStatusHistories.Where(x => x.InvoiceId == invoice.InvoiceId).ToListAsync());
        var outgoing = Assert.Single(await db.OutboxMessages.Where(x => x.AggregateId == invoice.InvoiceId).ToListAsync());
        Assert.Equal(InvoiceEvents.StatusChanged, outgoing.EventType);
        Assert.Equal(OutboxStatus.PENDING, outgoing.Status);
    }

    private async Task AssertUnchangedAsync(Invoice invoice, PaymentIntent intent)
    {
        using var dataScope = TenantData.ForSystem();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        var updated = await db.Invoices.SingleAsync(x => x.InvoiceId == invoice.InvoiceId);
        Assert.Equal(InvoiceStatus.ISSUED, updated.Status);
        Assert.Equal(0m, updated.PaidAmount);
        Assert.Null(updated.PaidAt);
        Assert.Equal(invoice.Version, updated.Version);
        var unchanged = await db.PaymentIntents.SingleAsync(x => x.PaymentIntentId == intent.PaymentIntentId);
        Assert.Equal(PaymentIntentStatus.CREATED, unchanged.Status);
        Assert.Null(unchanged.ProviderSyncedAt);
        Assert.Empty(await db.PaymentTransactions.ToListAsync());
        Assert.Empty(await db.Receipts.ToListAsync());
        Assert.Empty(await db.PaymentWebhookEvents.ToListAsync());
        Assert.Empty(await db.InvoiceStatusHistories.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
    }
}
