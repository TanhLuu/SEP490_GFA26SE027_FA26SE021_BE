using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.Report5;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;
public sealed class Report5SettlementTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private const string Merchant = "report5-merchant", Checksum = "report5-fixture-checksum", Secret = "report5-fixture-reference";
    private sealed class Runtime : IPayOsRuntime
    {
        private static readonly PayOsDestination Destination = new(Merchant, Secret, new("https://provider.invalid/"), new("https://return.invalid/"), new("https://cancel.invalid/"));
        public Task<PayOsDestination> PlatformAsync(CancellationToken ct) => Task.FromResult(Destination);
        public Task<PayOsDestination> DestinationAsync(string clientId, string reference, CancellationToken ct) =>
            clientId == Merchant ? Task.FromResult(Destination) : throw new InvalidOperationException("Unexpected merchant configuration");
    }

    private sealed class Secrets : IPayOsSecretResolver
    {
        public Task<PayOsCredentials> ResolveAsync(string reference, CancellationToken ct)
        {
            Assert.Equal(Secret, reference);
            return Task.FromResult(new PayOsCredentials(Merchant, "report5-fixture-api-key", Checksum));
        }
    }

    private sealed record Order(long Code, long Amount, string Reference, DateTimeOffset PaidAt, bool Timeout = false);
    private sealed class Provider : HttpMessageHandler
    {
        public readonly ConcurrentDictionary<long, Order> Orders = new();
        public int QueryCalls;
        public bool GateFirstTwoQueries;
        private readonly TaskCompletionSource bothQueries = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public HttpClient Client { get; }

        public Provider() => Client = new HttpClient(this, disposeHandler: false);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("provider.invalid", request.RequestUri!.Host);
            Assert.Equal(Merchant, request.Headers.GetValues("x-client-id").Single());
            var code = long.Parse(request.RequestUri.Segments.Last());
            var order = Orders[code];
            var calls = Interlocked.Increment(ref QueryCalls);
            if (GateFirstTwoQueries && calls <= 2)
            {
                if (calls == 2)
                    bothQueries.TrySetResult();
                await bothQueries.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            }

            if (order.Timeout)
                throw new TaskCanceledException("Fixture provider timeout");
            var data = JsonSerializer.SerializeToElement(new { orderCode = order.Code, amount = order.Amount, amountPaid = order.Amount, status = "PAID", transactions = new[] { new { reference = order.Reference, amount = order.Amount, transactionDateTime = order.PaidAt.ToString("O") } } });
            // The real HTTP adapter verifies this signature and parses the provider response.
            var signature = PayOsProtocol.Sign(PayOsProtocol.DataInput(data), Checksum);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { code = "00", data, signature })
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                Client.Dispose();
            base.Dispose(disposing);
        }
    }

    private Report5Api Api(Provider provider) => new(fixture.ConnectionString, Report5Api.DirectoryFor("billing-payment-service", "BizConnect.BillingPayment.API"), services =>
    {
        services.RemoveAll<IPayOsRuntime>();
        services.AddSingleton<IPayOsRuntime>(new Runtime());
        services.RemoveAll<IPayOsClient>();
        services.AddSingleton<IPayOsClient>(new PayOsClient(provider.Client, new Secrets()));
    });
    private async Task<PaymentIntent> Seed(Provider provider, string? bankReference = null)
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Guid.NewGuid();
        await using var db = fixture.Open();
        var account = await db.PayoutAccounts.FirstOrDefaultAsync(x => x.TenantId == null && x.Status == ActiveStatus.ACTIVE);
        if (account is null)
        {
            account = new()
            {
                PayoutAccountId = Guid.NewGuid(), ScopeType = "PLATFORM", MerchantId = Merchant, Status = ActiveStatus.ACTIVE,
                CredentialCiphertext = new byte[32], CredentialKeyVersion = "test", CreatedAt = now, UpdatedAt = now, Version = Guid.NewGuid()
            };
            db.Add(account);
        }

        var invoice = new Invoice
        {
            InvoiceId = Guid.NewGuid(),
            TenantId = tenant,
            PayerType = PayerType.TENANT,
            PayerId = tenant,
            PayeeType = PayeeType.PLATFORM,
            PayeeId = null,
            SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION,
            SourceId = Guid.NewGuid(),
            InvoiceNumber = "R5-" + Guid.NewGuid().ToString("N"),
            Description = "Platform subscription", PriceSourceType = "PLATFORM_PLAN_VERSION", PriceSourceId = Guid.NewGuid(),
            Subtotal = 10000,
            TotalAmount = 10000,
            Status = InvoiceStatus.ISSUED,
            IssuedAt = now,
            DueAt = now.AddDays(1),
            CreatedAt = now,
            UpdatedAt = now
        };
        var code = Random.Shared.NextInt64(1, 9007199254740991);
        var intent = new PaymentIntent
        {
            PaymentIntentId = Guid.NewGuid(),
            InvoiceId = invoice.InvoiceId,
            PayoutAccountId = account.PayoutAccountId,
            ClientRequestId = Guid.NewGuid(),
            RequestedAmount = 10000,
            Status = PaymentIntentStatus.PENDING,
            ProviderReference = code.ToString(),
            DestinationReferenceSnapshot = Merchant,
            CreatedAt = now,
            UpdatedAt = now,
            ExpiresAt = now.AddDays(1)
        };
        db.AddRange(invoice, intent);
        await db.SaveChangesAsync();
        provider.Orders[code] = new(code, 10000, bankReference ?? Guid.NewGuid().ToString("N"), now);
        return intent;
    }

    private static object Payload(PaymentIntent intent, bool valid = true)
    {
        var data = JsonSerializer.SerializeToElement(new { orderCode = long.Parse(intent.ProviderReference!) });
        return new
        {
            data,
            signature = valid ? PayOsProtocol.Sign(PayOsProtocol.DataInput(data), Checksum) : new string ('0', 64)
        };
    }

    private async Task AssertSettled(PaymentIntent intent)
    {
        await using var db = fixture.Open();
        var invoice = await db.Invoices.SingleAsync(x => x.InvoiceId == intent.InvoiceId);
        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
        Assert.Equal(10000, invoice.PaidAmount);
        Assert.Equal(PaymentIntentStatus.SUCCEEDED, (await db.PaymentIntents.SingleAsync(x => x.PaymentIntentId == intent.PaymentIntentId)).Status);
        Assert.Equal(1, await db.PaymentTransactions.CountAsync(x => x.PaymentIntentId == intent.PaymentIntentId));
        Assert.Equal(invoice.PaidAmount, await db.PaymentTransactions.Where(x => x.InvoiceId == intent.InvoiceId && x.Status == PaymentTransactionStatus.SUCCEEDED && x.TransactionType == TransactionType.PAYMENT).SumAsync(x => x.Amount));
        Assert.Equal(1, await db.Receipts.CountAsync(x => x.InvoiceId == intent.InvoiceId));
        Assert.Equal(1, await db.OutboxMessages.CountAsync(x => x.AggregateId == intent.InvoiceId));
    }

    private async Task AssertUnsettled(PaymentIntent intent)
    {
        await using var db = fixture.Open();
        var invoice = await db.Invoices.SingleAsync(x => x.InvoiceId == intent.InvoiceId);
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        Assert.Equal(0, invoice.PaidAmount);
        Assert.Equal(PaymentIntentStatus.PENDING, (await db.PaymentIntents.SingleAsync(x => x.PaymentIntentId == intent.PaymentIntentId)).Status);
        Assert.False(await db.PaymentTransactions.AnyAsync(x => x.PaymentIntentId == intent.PaymentIntentId));
        Assert.False(await db.PaymentTransactions.AnyAsync(x => x.InvoiceId == intent.InvoiceId));
        Assert.False(await db.Receipts.AnyAsync(x => x.InvoiceId == intent.InvoiceId));
        Assert.False(await db.OutboxMessages.AnyAsync(x => x.AggregateId == intent.InvoiceId));
    }

    [Fact(DisplayName = "IT-BILL-007: Signed webhook and provider refresh race settle one invoice transaction receipt and outbox; webhook replay stays idempotent")]
    public async Task Concurrent_confirmation_and_replay_settle_once()
    {
        using var provider = new Provider
        {
            GateFirstTwoQueries = true
        };
        var intent = await Seed(provider);
        await using var api = Api(provider);
        using var client = api.CreateClient();
        async Task Webhook()
        {
            using var response = await client.PostAsJsonAsync("/api/billing/payos/webhook", Payload(intent));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        async Task Refresh()
        {
            using var scope = api.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSynchronizeKnown.PaymentSynchronizeKnownCommand(intent.PaymentIntentId), default);
        }

        await Task.WhenAll(Webhook(), Refresh());
        await Webhook();
        await AssertSettled(intent);
        await using var db = fixture.Open();
        Assert.Single(await db.PaymentWebhookEvents.ToArrayAsync(), x => x.Payload.Contains(intent.ProviderReference!));
    }

    [Fact(DisplayName = "IT-BILL-008: Malformed webhook invalid HMAC unknown order and authoritative amount mismatch never mutate invoice money")]
    public async Task Invalid_webhooks_do_not_settle()
    {
        using var provider = new Provider();
        var intent = await Seed(provider);
        await using var api = Api(provider);
        using var client = api.CreateClient();
        using (var malformed = await client.PostAsJsonAsync("/api/billing/payos/webhook", new { signature = "missing-data" }))
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        using (var invalid = await client.PostAsJsonAsync("/api/billing/payos/webhook", Payload(intent, false)))
            Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        Assert.Equal(0, provider.QueryCalls);
        await AssertUnsettled(intent);
        using (var unknown = await client.PostAsJsonAsync("/api/billing/payos/webhook", Payload(new PaymentIntent { ProviderReference = "9007199254740990" })))
            Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(0, provider.QueryCalls);
        var code = long.Parse(intent.ProviderReference!);
        provider.Orders[code] = provider.Orders[code] with
        {
            Amount = 9999
        };
        using (var mismatch = await client.PostAsJsonAsync("/api/billing/payos/webhook", Payload(intent)))
            Assert.Equal(HttpStatusCode.Conflict, mismatch.StatusCode);
        await AssertUnsettled(intent);
    }

    [Fact(DisplayName = "IT-BILL-009: Real payment settlement rolls back all financial writes on outbox fault and can recover safely")]
    public async Task Outbox_fault_rolls_back_settlement_then_retry_recovers()
    {
        using var provider = new Provider();
        var intent = await Seed(provider);
        await using var api = Api(provider);
        using var client = api.CreateClient();
        var name = "r5_fail_" + Guid.NewGuid().ToString("N");
        await fixture.Execute($"CREATE FUNCTION {name}() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.aggregate_id = '{intent.InvoiceId}'::uuid THEN RAISE EXCEPTION 'report5 injected fault' USING ERRCODE = '23514'; END IF; RETURN NEW; END $$; CREATE TRIGGER {name} BEFORE INSERT ON \"OutboxMessage\" FOR EACH ROW EXECUTE FUNCTION {name}();");
        try
        {
            using var failed = await client.PostAsJsonAsync("/api/billing/payos/webhook", Payload(intent));
            // BillingTransactions maps PostgreSQL CHECK faults to this controlled response.
            Assert.Equal(HttpStatusCode.BadRequest, failed.StatusCode);
            Assert.Equal("INVALID_REQUEST", JsonDocument.Parse(await failed.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());
            Assert.True(provider.QueryCalls > 0);
            await AssertUnsettled(intent);
            await using var db = fixture.Open();
            Assert.DoesNotContain(await db.PaymentWebhookEvents.ToArrayAsync(), x => x.Payload.Contains(intent.ProviderReference!));
        }
        finally
        {
            await fixture.Execute($"DROP TRIGGER {name} ON \"OutboxMessage\"; DROP FUNCTION {name}();");
        }

        using var retry = await client.PostAsJsonAsync("/api/billing/payos/webhook", Payload(intent));
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        await AssertSettled(intent);
    }

    [Fact(DisplayName = "IT-BILL-010: One verified provider transaction cannot pay two invoices")]
    public async Task Provider_transaction_cannot_be_reallocated()
    {
        using var provider = new Provider();
        var reference = Guid.NewGuid().ToString("N");
        var first = await Seed(provider, reference);
        var second = await Seed(provider, reference);
        await using var api = Api(provider);
        using var client = api.CreateClient();
        using (var paid = await client.PostAsJsonAsync("/api/billing/payos/webhook", Payload(first)))
            Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        using (var reused = await client.PostAsJsonAsync("/api/billing/payos/webhook", Payload(second)))
            Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        await AssertSettled(first);
        await AssertUnsettled(second);
    }

    [Fact(DisplayName = "IT-BILL-011: Actual provider HTTP timeout during refresh cannot mark a pending invoice PAID")]
    public async Task Provider_timeout_keeps_money_unsettled()
    {
        using var provider = new Provider();
        var intent = await Seed(provider);
        var code = long.Parse(intent.ProviderReference!);
        provider.Orders[code] = provider.Orders[code] with
        {
            Timeout = true
        };
        await using var api = Api(provider);
        using var scope = api.Services.CreateScope();
        var error = await Assert.ThrowsAsync<BillingException>(() => scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSynchronizeKnown.PaymentSynchronizeKnownCommand(intent.PaymentIntentId), default));
        Assert.Equal("PAYOS_TIMEOUT", error.Code);
        Assert.Equal(503, error.Status);
        await AssertUnsettled(intent);
    }
}
