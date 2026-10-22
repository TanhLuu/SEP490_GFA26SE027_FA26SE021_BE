using Microsoft.Extensions.Configuration;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using BizConnect.BillingPayment.Infrastructure.Invoices;
using BizConnect.BillingPayment.Infrastructure.Payments;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using BizConnect.BillingPayment.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PaymentWorkflowTests(PostgreSqlFixture fixture)
{
    private const string WebhookPath = "/api/billing/payos/webhook";
    private static readonly Guid Company = Guid.Parse("51050000-0000-0000-0000-000000006001");
    private static string CreatePath(Guid invoice) => "/api/billing/invoices/" + invoice + "/payment-intents";
    private static string IntentPath(Guid intent) => "/api/billing/payment-intents/" + intent;
    private static async Task<JsonElement> Body(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, received {response.StatusCode}: {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }
    private static async Task<Invoice> Arrange(TestDatabase database, bool configured = true)
    {
        await using var db = database.OpenContext(); await new BillingTestData(db).SeedAsync(true, true, default);
        var config = await db.TenantPaymentConfigurations.SingleAsync();
        if (configured) { config.Status = ActiveStatus.ACTIVE; config.IsDefault = true; config.DestinationReference = PayOsFixture.Client; config.SecretReference = "secret://fixture/payos"; }
        await db.SaveChangesAsync();
        var actor = new BillingActor(); var service = new BillingServiceActor();
        service.SetVerifiedIdentity(new("company-membership-service", null, ["billing.membership-fee.create"]));
        var outcome = await new InvoiceService(new InvoiceStore(db), actor, service, TimeProvider.System).CreateMembershipAsync(new()
        { MembershipFeeObligationId = Guid.NewGuid(), TenantId = BillingApi.TenantA, CompanyId = Company,
            MembershipPackageId = BillingTestData.PackageId, DueAt = DateTimeOffset.UtcNow.AddDays(7) }, default);
        return await db.Invoices.SingleAsync(x => x.InvoiceId == outcome.Invoice.InvoiceId);
    }
    private static async Task<Guid> Create(HttpClient client, Guid invoice, Guid request)
    {
        var result = await Body(await client.PostAsJsonAsync(CreatePath(invoice), new { clientRequestId = request }), HttpStatusCode.OK);
        Assert.Equal("PENDING", result.GetProperty("intent").GetProperty("status").GetString());
        Assert.NotNull(result.GetProperty("payUrl").GetString()); return result.GetProperty("intent").GetProperty("paymentIntentId").GetGuid();
    }
    private static async Task<long> OrderCode(TestDatabase database, Guid intent)
    {
        await using var db = database.OpenContext();
        return long.Parse((await db.PaymentIntents.SingleAsync(x => x.PaymentIntentId == intent)).ProviderReference!, CultureInfo.InvariantCulture);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task PaymentLaunch_PreservesUnpaidInvoiceUsesSnapshotAndIdempotentRequestAcrossHosts()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new PayOsFixture { QueryStatus = "PENDING" }; await using var one = new PaymentApi(database, transport); await using var two = new PaymentApi(database, transport);
        using var a = one.Client(); using var b = two.Client(); var request = Guid.NewGuid();
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => (i % 2 == 0 ? a : b).PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = request })));
        Assert.All(results, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode));
        var bodies = await Task.WhenAll(results.Select(x => Body(x, HttpStatusCode.OK)));
        Assert.Single(bodies.Select(x => x.GetProperty("intent").GetProperty("paymentIntentId").GetGuid()).Distinct());
        var createRequest = Assert.Single(transport.Requests.Where(x=>x.Kind=="create"));
        Assert.All(transport.Requests.Where(x=>x.Kind=="query"),x=>Assert.Equal(createRequest.OrderCode,x.OrderCode));
        await using var db = database.OpenContext(); var intent = Assert.Single(await db.PaymentIntents.ToArrayAsync());
        Assert.Equal(PayOsFixture.Client, intent.DestinationReferenceSnapshot); Assert.Equal(BillingTestData.ConfigurationId, intent.TenantPaymentConfigurationId);
        Assert.Equal(createRequest.OrderCode.ToString(CultureInfo.InvariantCulture), intent.ProviderReference);
        Assert.Equal(500000, intent.RequestedAmount); Assert.Equal(request, intent.ClientRequestId);
        var unpaid = await db.Invoices.SingleAsync(); Assert.Equal(0, unpaid.PaidAmount); Assert.Equal(InvoiceStatus.ISSUED, unpaid.Status);
        Assert.Equal(0, await db.PaymentTransactions.CountAsync()); Assert.Equal(0, await db.PaymentAllocations.CountAsync());
        var other = await Arrange(database);
        await Body(await b.PostAsJsonAsync(CreatePath(other.InvoiceId), new { clientRequestId = request }), HttpStatusCode.Conflict);
        Assert.Equal(2, await db.InvoiceStatusHistories.CountAsync(x => x.InvoiceId == invoice.InvoiceId));
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task PaymentAccess_RejectsOverridesForeignScopesMissingConfigurationAndClosedInvoicesWithoutCallingProvider()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database, false);
        using var transport = new PayOsFixture(); await using var api = new PaymentApi(database, transport);
        using var payer = api.Client();
        await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid(), amount = 1, provider = "PAYOS" }), HttpStatusCode.BadRequest);
        foreach (var user in new[] { "aa-a", "aa-b", "bo", "custom", "sa" })
        {
            using var denied = api.Client(user);
            await Body(await denied.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.Forbidden);
        }
        using var anonymous = api.Client(null);
        await Body(await anonymous.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.Unauthorized);
        await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        foreach (var status in new[] { InvoiceStatus.DRAFT, InvoiceStatus.VOID, InvoiceStatus.PAID })
        {
            await using var change = database.OpenContext(); var row = await change.Invoices.SingleAsync(); row.Status = status;
            row.PaidAmount = status == InvoiceStatus.PAID ? row.TotalAmount : 0;
            row.PaidAt = status == InvoiceStatus.PAID ? DateTimeOffset.UtcNow : null;
            await change.SaveChangesAsync();
            await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.Conflict);
        }
        await using (var change = database.OpenContext())
        {
            var row = await change.Invoices.SingleAsync(); row.Status = InvoiceStatus.ISSUED; row.PaidAmount = 0; row.PaidAt = null;
            var config = await change.TenantPaymentConfigurations.SingleAsync(); config.Status = ActiveStatus.ACTIVE; config.IsDefault = true;
            config.DestinationReference = PayOsFixture.Client; config.SecretReference = null;
            await change.SaveChangesAsync();
        }
        await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        await using (var change = database.OpenContext())
        {
            var configuration = await change.TenantPaymentConfigurations.SingleAsync();
            configuration.SecretReference = "secret://fixture/payos";
            // Channel.Status selects the platform's provider; it does not disable an association's own merchant.
            // The association's configuration status is the authoritative switch for this payment.
            configuration.Status = ActiveStatus.INACTIVE; configuration.IsDefault = false; await change.SaveChangesAsync();
        }
        await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        Assert.Empty(transport.Requests); await using var db = database.OpenContext(); Assert.Empty(await db.PaymentIntents.ToArrayAsync());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task SignedWebhook_SettlesAtomicallyAndDuplicateReplayLeavesOneFinancialTransitionAndSafeEvent()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new PayOsFixture(); await using var api = new PaymentApi(database, transport); using var client = api.Client(); var request = Guid.NewGuid();
        var intent = await Create(client, invoice.InvoiceId, request); var webhook = PayOsFixture.Webhook(await OrderCode(database, intent));
        using var provider = api.Client(null);
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.OK, (await provider.PostAsJsonAsync(WebhookPath, webhook)).StatusCode);
        var polling = await Body(await client.GetAsync(IntentPath(intent)), HttpStatusCode.OK);
        Assert.Equal("SUCCEEDED", polling.GetProperty("intent").GetProperty("status").GetString());
        Assert.Equal("PAID", polling.GetProperty("invoice").GetProperty("status").GetString());
        Assert.Equal(500000, polling.GetProperty("invoice").GetProperty("paidAmount").GetDecimal());
        Assert.Equal(0, polling.GetProperty("invoice").GetProperty("remainingAmount").GetDecimal());
        foreach (var handle in new[] { "bo", "custom", "aa-b" })
        {
            using var denied = api.Client(handle);
            await Body(await denied.GetAsync(IntentPath(intent)), HttpStatusCode.Forbidden);
        }
        await using var db = database.OpenContext(); var paid = await db.Invoices.SingleAsync(); Assert.Equal(InvoiceStatus.PAID, paid.Status);
        Assert.Equal(500000, paid.PaidAmount); Assert.NotNull(paid.PaidAt);
        var transaction = Assert.Single(await db.PaymentTransactions.ToArrayAsync());
        Assert.Equal(PaymentTransactionStatus.SUCCEEDED, transaction.Status); Assert.Equal(TransactionType.PAYMENT, transaction.TransactionType);
        Assert.NotNull(transaction.VerifiedAt); Assert.NotNull(transaction.OccurredAt); Assert.Null(transaction.FailureCode);
        Assert.Equal("PAYOS-FT" + await OrderCode(database, intent), transaction.ProviderTransactionId);
        Assert.Single(await db.PaymentAllocations.ToArrayAsync()); Assert.Single(await db.PaymentWebhookEvents.ToArrayAsync());
        var history = await db.InvoiceStatusHistories.SingleAsync(x => x.ToStatus == InvoiceStatus.PAID);
        Assert.Equal(ActorType.PROVIDER, history.ChangedByType); Assert.Null(history.ChangedById);
        var outgoing = await db.OutboxMessages.SingleAsync(x => x.EventType == InvoiceEvents.StatusChanged);
        Assert.Equal(OutboxStatus.PENDING, outgoing.Status); Assert.Null(outgoing.PublishedAt); Assert.Equal(1, outgoing.PayloadVersion);
        var payload = JsonSerializer.Deserialize<JsonElement>(outgoing.Payload);
        Assert.Equal(11, payload.EnumerateObject().Count()); Assert.Equal(invoice.SourceId, payload.GetProperty("sourceId").GetGuid());
        Assert.Equal("COMPANY", payload.GetProperty("payerType").GetString()); Assert.Equal("TENANT", payload.GetProperty("payeeType").GetString());
        foreach (var text in new[] { (await db.PaymentWebhookEvents.SingleAsync()).Payload, outgoing.Payload,
            (await client.GetStringAsync(IntentPath(intent))) })
        {
            Assert.DoesNotContain(PayOsFixture.Checksum, text); Assert.DoesNotContain(PayOsFixture.ApiKey, text);
            Assert.DoesNotContain((string)webhook["signature"]!, text); Assert.DoesNotContain("secret://fixture/payos", text);
        }
        Assert.False(db.Database.HasPendingModelChanges());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task InvalidWebhook_SignatureMalformedForeignOrderAndAmountMismatchCannotMutateMoney()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new PayOsFixture(); await using var api = new PaymentApi(database, transport); using var client = api.Client();
        using var provider = api.Client(null); var request = Guid.NewGuid(); var intent = await Create(client, invoice.InvoiceId, request);
        var order = await OrderCode(database, intent);
        var bad = PayOsFixture.Webhook(order); bad["signature"] = new string('0', 64);
        await Body(await provider.PostAsJsonAsync(WebhookPath, bad), HttpStatusCode.Unauthorized);
        await Body(await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(order, tamper: true)), HttpStatusCode.Unauthorized);
        await Body(await provider.PostAsJsonAsync(WebhookPath, new { code = "00", data = new { amount = 1 }, signature = new string('0', 64) }), HttpStatusCode.BadRequest);
        // An unknown order (including PayOS's webhook URL check) is acknowledged without any state change.
        Assert.Equal(HttpStatusCode.OK, (await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(order + 1))).StatusCode);
        transport.WrongAmount = true;
        await Body(await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(order)), HttpStatusCode.Conflict);
        await using var db = database.OpenContext();
        Assert.Equal(0, (await db.Invoices.SingleAsync()).PaidAmount); Assert.Empty(await db.PaymentTransactions.ToArrayAsync());
        Assert.Empty(await db.PaymentAllocations.ToArrayAsync()); Assert.Empty(await db.PaymentWebhookEvents.ToArrayAsync());
        Assert.Equal(2, await db.InvoiceStatusHistories.CountAsync()); Assert.Single(await db.OutboxMessages.ToArrayAsync());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task ConcurrentWebhooks_AcrossIndependentHostsApplyOneTransactionAllocationHistoryAndOutbox()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new PayOsFixture(); await using var first = new PaymentApi(database, transport); await using var second = new PaymentApi(database, transport);
        using var payer = first.Client(); using var one = first.Client(null); using var two = second.Client(null);
        var request = Guid.NewGuid(); var intent = await Create(payer, invoice.InvoiceId, request);
        var webhook = PayOsFixture.Webhook(await OrderCode(database, intent));
        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => (i % 2 == 0 ? one : two).PostAsJsonAsync(WebhookPath, webhook)));
        Assert.All(responses, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode));
        await AssertOneSettlement(database);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task ConcurrentRefreshAndWebhook_UseCommittedStateInsteadOfStaleSnapshot()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var transport = new PayOsFixture();
        await using var first = new PaymentApi(database, transport); await using var second = new PaymentApi(database, transport);
        using var payer = first.Client(); using var provider = second.Client(null);
        var request = Guid.NewGuid(); var intent = await Create(payer, invoice.InvoiceId, request);
        transport.ArmQueryBarrier(async () => { entered.TrySetResult(); await release.Task.WaitAsync(TimeSpan.FromSeconds(10)); });
        var query = payer.PostAsync(IntentPath(intent) + "/refresh", null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try { Assert.Equal(HttpStatusCode.OK, (await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(await OrderCode(database, intent)))).StatusCode); }
        finally { release.TrySetResult(); }
        await Body(await query, HttpStatusCode.OK); await AssertOneSettlement(database);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task UncertainCreate_QueryRecoversWithoutAnotherCreateOrRedirectFinancialAuthority()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new PayOsFixture { Failure = "network" }; await using var api = new PaymentApi(database, transport); using var client = api.Client();
        var request = Guid.NewGuid();
        var failure = await Body(await client.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = request }), HttpStatusCode.BadGateway);
        Assert.DoesNotContain("fixture-raw-provider-secret", failure.ToString());
        await using var db = database.OpenContext(); var stored = await db.PaymentIntents.SingleAsync(); Assert.Equal(PaymentIntentStatus.CREATED, stored.Status);
        transport.Failure = null; transport.QueryStatus = "PENDING";
        var retry = await Body(await client.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = request }), HttpStatusCode.OK);
        Assert.Equal(stored.PaymentIntentId, retry.GetProperty("intent").GetProperty("paymentIntentId").GetGuid());
        Assert.NotEmpty(transport.Requests);
        Assert.All(transport.Requests,x=>{Assert.Equal("query",x.Kind);Assert.Equal(stored.ProviderReference,x.OrderCode.ToString(CultureInfo.InvariantCulture));});
        var pending = await Body(await client.PostAsync(IntentPath(stored.PaymentIntentId) + "/refresh", null), HttpStatusCode.OK);
        Assert.Equal("PENDING", pending.GetProperty("status").GetString()); Assert.Equal(0, (await db.Invoices.SingleAsync()).PaidAmount);
        transport.QueryStatus = "PAID";
        var success = await Body(await client.PostAsync(IntentPath(stored.PaymentIntentId) + "/refresh", null), HttpStatusCode.OK);
        Assert.Equal("SUCCEEDED", success.GetProperty("status").GetString()); Assert.All(transport.Requests, x => Assert.Equal("query", x.Kind));
        await using var inspect = database.OpenContext(); Assert.Equal(InvoiceStatus.PAID, (await inspect.Invoices.SingleAsync()).Status);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task VerifiedTerminalFailure_CannotBeRewrittenAsSuccessAndQueryMismatchDoesNotPay()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new PayOsFixture(); await using var api = new PaymentApi(database, transport);
        using var client = api.Client(); using var provider = api.Client(null); var request = Guid.NewGuid(); var intent = await Create(client, invoice.InvoiceId, request);
        var order = await OrderCode(database, intent);
        transport.WrongAmount = true;
        await Body(await client.PostAsync(IntentPath(intent) + "/refresh", null), HttpStatusCode.Conflict);
        transport.WrongAmount = false; transport.QueryStatus = "CANCELLED";
        Assert.Equal(HttpStatusCode.OK, (await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(order))).StatusCode);
        transport.QueryStatus = "PAID";
        await Body(await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(order)), HttpStatusCode.OK);
        await using var db = database.OpenContext();
        var cancelled = await db.PaymentIntents.SingleAsync();
        Assert.Equal(PaymentIntentStatus.CANCELLED, cancelled.Status);
        Assert.Equal("PAID", cancelled.ProviderStatus); Assert.Equal(invoice.TotalAmount, cancelled.ProviderAmountPaid);
        Assert.Equal(InvoiceStatus.VOID, (await db.Invoices.SingleAsync()).Status);
        Assert.Equal(0, (await db.Invoices.SingleAsync()).PaidAmount); Assert.Empty(await db.PaymentTransactions.ToArrayAsync());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task SmallerPersistedOrderCannotAllocatePartOfInvoice()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new PayOsFixture(); await using var api = new PaymentApi(database, transport); using var provider = api.Client(null);
        var intentId = Guid.NewGuid(); const long legacyOrder = 7001;
        transport.Amounts[legacyOrder] = 200000;
        await using (var db = database.OpenContext())
        {
            db.PaymentIntents.Add(new PaymentIntent { PaymentIntentId = intentId, InvoiceId = invoice.InvoiceId,
                PaymentChannelId = BillingTestData.ChannelId, TenantPaymentConfigurationId = BillingTestData.ConfigurationId,
                DestinationReferenceSnapshot = PayOsFixture.Client, ClientRequestId = Guid.NewGuid(), RequestedAmount = 200000, Status = PaymentIntentStatus.PENDING,
                ProviderReference = legacyOrder.ToString(CultureInfo.InvariantCulture), CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await Body(await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(legacyOrder, 200000)), HttpStatusCode.OK);
        await using var inspect = database.OpenContext();
        var held = await inspect.PaymentIntents.SingleAsync();
        Assert.Equal("PAID", held.ProviderStatus); Assert.Equal(200000, held.ProviderAmountPaid);
        var row = await inspect.Invoices.SingleAsync();
        Assert.Equal(InvoiceStatus.ISSUED, row.Status); Assert.Equal(0, row.PaidAmount); Assert.Null(row.PaidAt);
        Assert.Empty(await inspect.PaymentTransactions.ToArrayAsync()); Assert.Empty(await inspect.PaymentAllocations.ToArrayAsync());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task DuplicateProviderTransaction_OnDifferentIntentAndOverpaymentNeverDoubleAllocates()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new PayOsFixture { Reference = "FT-SAME-TRANSFER", QueryStatus = "PENDING" }; await using var api = new PaymentApi(database, transport);
        using var client = api.Client(); using var provider = api.Client(null);
        var one = await Create(client, invoice.InvoiceId, Guid.NewGuid());
        var otherInvoice = await Arrange(database);
        var two = await Create(client, otherInvoice.InvoiceId, Guid.NewGuid());
        transport.QueryStatus = "PAID";
        Assert.Equal(HttpStatusCode.OK, (await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(await OrderCode(database, one)))).StatusCode);
        await Body(await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(await OrderCode(database, two))), HttpStatusCode.Conflict);
        transport.Reference = "FT-OTHER-TRANSFER";
        await Body(await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(await OrderCode(database, one))), HttpStatusCode.Conflict);
        await AssertOneSettlement(database, invoice.InvoiceId);
        await using var check = database.OpenContext();
        Assert.Equal(0,(await check.Invoices.SingleAsync(x=>x.InvoiceId==otherInvoice.InvoiceId)).PaidAmount);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task SettlementFailure_AfterSqlBeforeCommitRollsBackAllFinancialRecordsAndAllowsSafeRetry()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new PayOsFixture(); await using var api = new PaymentApi(database, transport); using var payer = api.Client();
        var request = Guid.NewGuid(); var intent = await Create(payer, invoice.InvoiceId, request);
        var webhook = JsonSerializer.SerializeToElement(PayOsFixture.Webhook(await OrderCode(database, intent)));
        await using (var db = new BillingPaymentDbContext(new DbContextOptionsBuilder<BillingPaymentDbContext>()
            .UseNpgsql(database.ConnectionString).AddInterceptors(new FailAfterSql()).Options))
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
            { ["PayOS:ReturnUrl"] = "https://example.invalid/return", ["PayOS:CancelUrl"] = "https://example.invalid/cancel" }).Build();
            var runtime = new PayOsRuntime(config, new TestingEnvironment());
            var service = new PaymentService(new PaymentStore(db), new BillingActor(), runtime,
                new PayOsClient(new HttpClient(transport, false), transport), TimeProvider.System);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.PayOsWebhookAsync(webhook.GetProperty("data"),
                webhook.GetProperty("signature").GetString()!, default));
        }
        await using (var db = database.OpenContext())
        {
            Assert.Equal(0, (await db.Invoices.SingleAsync()).PaidAmount); Assert.Empty(await db.PaymentTransactions.ToArrayAsync());
            Assert.Empty(await db.PaymentAllocations.ToArrayAsync()); Assert.Empty(await db.PaymentWebhookEvents.ToArrayAsync());
            Assert.Equal(PaymentIntentStatus.PENDING, (await db.PaymentIntents.SingleAsync()).Status);
            Assert.Equal(2, await db.InvoiceStatusHistories.CountAsync()); Assert.Single(await db.OutboxMessages.ToArrayAsync());
        }
        using var provider = api.Client(null);
        Assert.Equal(HttpStatusCode.OK, (await provider.PostAsJsonAsync(WebhookPath, PayOsFixture.Webhook(await OrderCode(database, intent)))).StatusCode);
        await AssertOneSettlement(database);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task PlatformAndEventDestinations_UseAuthoritativePayeeAndPlatformNeverUsesTenantConfiguration()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await Arrange(database);
        InvoiceDraft platform; InvoiceDraft eventFee; InvoiceDraft foreignEvent;
        await using (var db = database.OpenContext())
        {
            platform = InvoiceRules.CreateDraft(InvoiceSourceType.PLATFORM_SUBSCRIPTION, Guid.NewGuid(),
                new(BillingApi.TenantA, PayerType.TENANT, BillingApi.TenantA, PayeeType.PLATFORM, null),
                [new("Platform subscription fixture", 1, 500000, "PLATFORM_SUBSCRIPTION", Guid.NewGuid())], null, DateTimeOffset.UtcNow, ActorType.SYSTEM, null);
            eventFee = InvoiceRules.CreateDraft(InvoiceSourceType.EVENT_FEE, Guid.NewGuid(),
                new(BillingApi.TenantA, PayerType.COMPANY, Company, PayeeType.TENANT, BillingApi.TenantA),
                [new("Event fee fixture", 1, 500000, "EVENT", Guid.NewGuid())], null, DateTimeOffset.UtcNow, ActorType.SYSTEM, null);
            foreignEvent = InvoiceRules.CreateDraft(InvoiceSourceType.EVENT_FEE, Guid.NewGuid(),
                new(BillingApi.TenantB, PayerType.COMPANY, Company, PayeeType.TENANT, BillingApi.TenantB),
                [new("Foreign event fixture", 1, 500000, "EVENT", Guid.NewGuid())], null, DateTimeOffset.UtcNow, ActorType.SYSTEM, null);
            foreach (var draft in new[] { platform, eventFee, foreignEvent })
            {
                var issued = InvoiceRules.Transition(draft.Invoice, InvoiceStatus.ISSUED, 0, DateTimeOffset.UtcNow, ActorType.SYSTEM, null, "Fixture issue");
                db.Invoices.Add(draft.Invoice); db.InvoiceLines.AddRange(draft.Lines); db.InvoiceStatusHistories.AddRange(draft.InitialHistory, issued);
            }
            var channel = await db.PaymentChannels.SingleAsync(); channel.Status = ActiveStatus.ACTIVE;
            await db.SaveChangesAsync();
        }
        using var transport = new PayOsFixture(); await using var unconfigured = new PaymentApi(database, transport); using var aa = unconfigured.Client("aa-a");
        await Body(await aa.PostAsJsonAsync(CreatePath(platform.Invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        Assert.Empty(transport.Requests);
        await using var api = new PaymentApi(database, transport, settings: new()
        { ["PayOS:PlatformClientId"] = PayOsFixture.PlatformClient, ["PayOS:PlatformSecretReference"] = PayOsFixture.PlatformReference });
        using var platformPayer = api.Client("aa-a"); using var companyPayer = api.Client();
        var platformIntent = await Create(platformPayer, platform.Invoice.InvoiceId, Guid.NewGuid());
        await Create(companyPayer, eventFee.Invoice.InvoiceId, Guid.NewGuid());
        await Body(await companyPayer.PostAsJsonAsync(CreatePath(foreignEvent.Invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        await using var inspect = database.OpenContext(); var saved = await inspect.PaymentIntents.SingleAsync(x => x.PaymentIntentId == platformIntent);
        Assert.Null(saved.TenantPaymentConfigurationId); Assert.Equal(PayOsFixture.PlatformClient, saved.DestinationReferenceSnapshot);
        Assert.Equal(2, transport.Requests.Count); Assert.Contains(transport.Requests, x => x.ClientId == PayOsFixture.PlatformClient);
    }

    private static async Task AssertOneSettlement(TestDatabase database, Guid? invoiceId = null)
    {
        await using var db = database.OpenContext();
        Assert.Single(await db.PaymentTransactions.ToArrayAsync()); Assert.Single(await db.PaymentAllocations.ToArrayAsync());
        Assert.Single(await db.PaymentWebhookEvents.ToArrayAsync()); Assert.Equal(500000, (await db.Invoices.SingleAsync(x=>invoiceId==null || x.InvoiceId==invoiceId)).PaidAmount);
        Assert.Equal(1, await db.InvoiceStatusHistories.CountAsync(x => x.ToStatus == InvoiceStatus.PAID));
        Assert.Equal(1, await db.OutboxMessages.CountAsync(x => x.EventType == InvoiceEvents.StatusChanged));
    }
    private sealed class FailAfterSql : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default) =>
            throw new InvalidOperationException("Controlled SQL-before-commit rollback");
    }
    private sealed class TestingEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "BizConnect.BillingPayment.IntegrationTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
