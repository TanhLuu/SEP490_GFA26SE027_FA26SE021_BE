using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests.Features.PayOsWebhook;

/// <summary>Provider adapter contracts; these cases require no PostgreSQL container.</summary>
[Trait("Flow", "MF02")]
public sealed class PayOsClientContractTests
{
    private static readonly PayOsDestination Destination = new(TestPayOsSecretResolver.DefaultClientId, "integration-secret",
        new Uri("https://api-merchant.payos.vn/"), new Uri("https://example.com/return"), new Uri("https://example.com/cancel"));

    [Fact]
    public async Task FixedIndependentWebhookSignature_IsAcceptedByProductionClient()
    {
        using var http = new HttpClient(new TestPayOsHandler());
        var client = new PayOsClient(http, new TestPayOsSecretResolver());
        var payload = TestPayOsPayloads.Webhook(9001, 250000, "TXN_9001");

        var valid = await client.VerifyWebhookAsync(Destination, payload.Data,
            "a73d12685a146a53f057725d20cb47e6e585a2cc2a80464893329359a87d7783", CancellationToken.None);

        Assert.True(valid);
    }

    [Fact]
    public async Task TamperedWebhookAmount_IsRejectedByProductionClient()
    {
        using var http = new HttpClient(new TestPayOsHandler());
        var client = new PayOsClient(http, new TestPayOsSecretResolver());
        var changed = TestPayOsPayloads.Webhook(9001, 1, "TXN_9001");

        var valid = await client.VerifyWebhookAsync(Destination, changed.Data,
            "a73d12685a146a53f057725d20cb47e6e585a2cc2a80464893329359a87d7783", CancellationToken.None);

        Assert.False(valid);
    }

    [Fact]
    public async Task SignedProviderResponse_IsParsedIntoVerifiedPayment()
    {
        var handler = new TestPayOsHandler();
        var occurredAt = new DateTimeOffset(2026, 11, 21, 13, 0, 0, TimeSpan.Zero);
        handler.Paid(9001, 250000, "TXN_9001", occurredAt);
        using var http = new HttpClient(handler);
        var client = new PayOsClient(http, new TestPayOsSecretResolver());

        var payment = await client.QueryAsync(Destination, 9001, CancellationToken.None);

        Assert.Equal("PAID", payment.Status);
        Assert.Equal(250000, payment.AmountPaid);
        Assert.Equal("TXN_9001", payment.Reference);
        Assert.Equal(occurredAt, payment.PaidAt);
    }

    [Fact]
    public async Task ForgedProviderResponse_ThrowsSignatureError()
    {
        var handler = new TestPayOsHandler { InvalidResponseSignature = true };
        handler.Paid(9001, 250000, "TXN_9001", DateTimeOffset.UtcNow);
        using var http = new HttpClient(handler);
        var client = new PayOsClient(http, new TestPayOsSecretResolver());

        var error = await Assert.ThrowsAsync<BillingException>(() => client.QueryAsync(Destination, 9001, CancellationToken.None));

        Assert.Equal(502, error.Status);
        Assert.Equal("PAYOS_RESPONSE_SIGNATURE_INVALID", error.Code);
    }
}
