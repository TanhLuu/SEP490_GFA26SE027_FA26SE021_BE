using Microsoft.Extensions.Configuration;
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
using BizConnect.BillingPayment.Infrastructure.Seeding;
using BizConnect.BillingPayment.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PaymentWorkflowTests(PostgreSqlFixture fixture)
{
    private const string IpnPath = "/api/billing/momo/ipn";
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
        await using var db = database.OpenContext(); await new DevelopmentDataSeeder(db).SeedAsync(true, true, default);
        var config = await db.TenantPaymentConfigurations.SingleAsync();
        if (configured) { config.Status = ActiveStatus.ACTIVE; config.IsDefault = true; config.DestinationReference = "FIXTURE"; config.SecretReference = "secret://fixture/momo"; }
        await db.SaveChangesAsync();
        var actor = new BillingActor(); var service = new BillingServiceActor();
        service.SetVerifiedIdentity(new("company-membership-service", null, ["billing.membership-fee.create"]));
        var outcome = await new InvoiceService(new InvoiceStore(db), actor, service, TimeProvider.System).CreateMembershipAsync(new()
        { MembershipFeeObligationId = Guid.NewGuid(), TenantId = BillingApi.TenantA, CompanyId = Company,
            MembershipTierId = DevelopmentDataSeeder.TierId, DueAt = DateTimeOffset.UtcNow.AddDays(7) }, default);
        return await db.Invoices.SingleAsync(x => x.InvoiceId == outcome.Invoice.InvoiceId);
    }
    private static async Task<Guid> Create(HttpClient client, Guid invoice, Guid request)
    {
        var result = await Body(await client.PostAsJsonAsync(CreatePath(invoice), new { clientRequestId = request }), HttpStatusCode.OK);
        Assert.Equal("PENDING", result.GetProperty("intent").GetProperty("status").GetString());
        Assert.NotNull(result.GetProperty("payUrl").GetString()); return result.GetProperty("intent").GetProperty("paymentIntentId").GetGuid();
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task PaymentLaunch_PreservesUnpaidInvoiceUsesSnapshotAndIdempotentRequestAcrossHosts()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new MoMoFixture(); await using var one = new PaymentApi(database, transport); await using var two = new PaymentApi(database, transport);
        using var a = one.Client(); using var b = two.Client(); var request = Guid.NewGuid();
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => (i % 2 == 0 ? a : b).PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = request })));
        Assert.All(results, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode));
        var bodies = await Task.WhenAll(results.Select(x => Body(x, HttpStatusCode.OK)));
        Assert.Single(bodies.Select(x => x.GetProperty("intent").GetProperty("paymentIntentId").GetGuid()).Distinct());
        Assert.Single(transport.Requests);
        await using var db = database.OpenContext(); var intent = Assert.Single(await db.PaymentIntents.ToArrayAsync());
        Assert.Equal("FIXTURE", intent.DestinationReferenceSnapshot); Assert.Equal(DevelopmentDataSeeder.ConfigurationId, intent.TenantPaymentConfigurationId);
        Assert.Equal("BP-" + intent.PaymentIntentId.ToString("N"), intent.ProviderReference);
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
        using var transport = new MoMoFixture(); await using var api = new PaymentApi(database, transport);
        using var payer = api.Client();
        await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid(), amount = 1, currency = "USD", provider = "MOMO" }), HttpStatusCode.BadRequest);
        foreach (var user in new[] { "aa-a", "aa-b", "bo", "custom", "sa" })
        {
            using var denied = api.Client(user);
            await Body(await denied.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.Forbidden);
        }
        using var anonymous = api.Client(null);
        await Body(await anonymous.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.Unauthorized);
        await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        foreach (var status in new[] { InvoiceStatus.DRAFT, InvoiceStatus.VOID, InvoiceStatus.PAID, InvoiceStatus.REFUNDED })
        {
            await using var change = database.OpenContext(); var row = await change.Invoices.SingleAsync(); row.Status = status; await change.SaveChangesAsync();
            await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.Conflict);
        }
        await using (var change = database.OpenContext())
        {
            var row = await change.Invoices.SingleAsync(); row.Status = InvoiceStatus.ISSUED;
            var config = await change.TenantPaymentConfigurations.SingleAsync(); config.Status = ActiveStatus.ACTIVE; config.IsDefault = true;
            config.DestinationReference = "FIXTURE"; config.SecretReference = "secret://fixture/momo";
            var channel = await change.PaymentChannels.SingleAsync(); channel.Code = "OTHER_MOMO"; await change.SaveChangesAsync();
        }
        await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        await using (var change = database.OpenContext())
        { var channel = await change.PaymentChannels.SingleAsync(); channel.Code = "MOMO"; channel.Status = ActiveStatus.INACTIVE; await change.SaveChangesAsync(); }
        await Body(await payer.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        Assert.Empty(transport.Requests); await using var db = database.OpenContext(); Assert.Empty(await db.PaymentIntents.ToArrayAsync());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task SignedIpn_SettlesAtomicallyAndDuplicateReplayLeavesOneFinancialTransitionAndSafeEvent()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new MoMoFixture(); await using var api = new PaymentApi(database, transport); using var client = api.Client(); var request = Guid.NewGuid();
        var intent = await Create(client, invoice.InvoiceId, request); var ipn = MoMoFixture.Ipn(invoice.InvoiceId, intent, request);
        using var provider = api.Client(null);
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.NoContent, (await provider.PostAsJsonAsync(IpnPath, ipn)).StatusCode);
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
        Assert.Equal("123456789", transaction.ProviderTransactionId);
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
        { Assert.DoesNotContain(MoMoFixture.Secret, text); Assert.DoesNotContain(MoMoFixture.Access, text); Assert.DoesNotContain(ipn.Signature!, text); Assert.DoesNotContain("secret://fixture/momo", text); }
        Assert.False(db.Database.HasPendingModelChanges());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task InvalidIpn_SignatureAmountPartnerRequestAndMalformedFieldsCannotMutateMoney()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new MoMoFixture(); await using var api = new PaymentApi(database, transport); using var client = api.Client();
        using var provider = api.Client(null); var request = Guid.NewGuid(); var intent = await Create(client, invoice.InvoiceId, request);
        var bad = MoMoFixture.Ipn(invoice.InvoiceId, intent, request); bad.Signature = new string('0', 64);
        await Body(await provider.PostAsJsonAsync(IpnPath, bad), HttpStatusCode.Unauthorized);
        foreach (var mutation in new Action<MoMoIpn>[] { x => x.Amount++, x => x.PartnerCode = "OTHER", x => x.RequestId = Guid.NewGuid().ToString("N") })
        {
            bad = MoMoFixture.Ipn(invoice.InvoiceId, intent, request); mutation(bad); MoMoFixture.SignIpn(bad);
            await Body(await provider.PostAsJsonAsync(IpnPath, bad), HttpStatusCode.Conflict);
        }
        bad = MoMoFixture.Ipn(invoice.InvoiceId, intent, request); bad.Amount = null;
        await Body(await provider.PostAsJsonAsync(IpnPath, bad), HttpStatusCode.BadRequest);
        bad = MoMoFixture.Ipn(invoice.InvoiceId, Guid.NewGuid(), request);
        await Body(await provider.PostAsJsonAsync(IpnPath, bad), HttpStatusCode.NotFound);
        await using var db = database.OpenContext();
        Assert.Equal(0, (await db.Invoices.SingleAsync()).PaidAmount); Assert.Empty(await db.PaymentTransactions.ToArrayAsync());
        Assert.Empty(await db.PaymentAllocations.ToArrayAsync()); Assert.Empty(await db.PaymentWebhookEvents.ToArrayAsync());
        Assert.Equal(2, await db.InvoiceStatusHistories.CountAsync()); Assert.Single(await db.OutboxMessages.ToArrayAsync());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task ConcurrentIpn_AcrossIndependentHostsAppliesOneTransactionAllocationHistoryAndOutbox()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new MoMoFixture(); await using var first = new PaymentApi(database, transport); await using var second = new PaymentApi(database, transport);
        using var payer = first.Client(); using var one = first.Client(null); using var two = second.Client(null);
        var request = Guid.NewGuid(); var intent = await Create(payer, invoice.InvoiceId, request); var ipn = MoMoFixture.Ipn(invoice.InvoiceId, intent, request);
        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => (i % 2 == 0 ? one : two).PostAsJsonAsync(IpnPath, ipn)));
        Assert.All(responses, x => Assert.Equal(HttpStatusCode.NoContent, x.StatusCode));
        await AssertOneSettlement(database);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task ConcurrentQueryAndIpn_UsesCommittedStateInsteadOfStaleSnapshot()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var transport = new MoMoFixture { QueryBarrier = async () => { entered.TrySetResult(); await release.Task.WaitAsync(TimeSpan.FromSeconds(10)); } };
        await using var first = new PaymentApi(database, transport); await using var second = new PaymentApi(database, transport);
        using var payer = first.Client(); using var provider = second.Client(null);
        var request = Guid.NewGuid(); var intent = await Create(payer, invoice.InvoiceId, request);
        var query = payer.PostAsync(IntentPath(intent) + "/refresh", null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try { Assert.Equal(HttpStatusCode.NoContent, (await provider.PostAsJsonAsync(IpnPath, MoMoFixture.Ipn(invoice.InvoiceId, intent, request))).StatusCode); }
        finally { release.TrySetResult(); }
        await Body(await query, HttpStatusCode.OK); await AssertOneSettlement(database);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task UncertainCreate_QueryRecoversWithoutAnotherCreateOrRedirectFinancialAuthority()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new MoMoFixture { Failure = "network" }; await using var api = new PaymentApi(database, transport); using var client = api.Client();
        var request = Guid.NewGuid();
        var failure = await Body(await client.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = request }), HttpStatusCode.BadGateway);
        Assert.DoesNotContain("fixture-raw-provider-secret", failure.ToString());
        await using var db = database.OpenContext(); var stored = await db.PaymentIntents.SingleAsync(); Assert.Equal(PaymentIntentStatus.CREATED, stored.Status);
        transport.Failure = null; transport.QueryResultCode = 1000;
        var retry = await Body(await client.PostAsJsonAsync(CreatePath(invoice.InvoiceId), new { clientRequestId = request }), HttpStatusCode.OK);
        Assert.Equal(stored.PaymentIntentId, retry.GetProperty("intent").GetProperty("paymentIntentId").GetGuid()); Assert.Empty(transport.Requests);
        var pending = await Body(await client.PostAsync(IntentPath(stored.PaymentIntentId) + "/refresh", null), HttpStatusCode.OK);
        Assert.Equal("PENDING", pending.GetProperty("status").GetString()); Assert.Equal(0, (await db.Invoices.SingleAsync()).PaidAmount);
        transport.QueryResultCode = 0;
        var success = await Body(await client.PostAsync(IntentPath(stored.PaymentIntentId) + "/refresh", null), HttpStatusCode.OK);
        Assert.Equal("SUCCEEDED", success.GetProperty("status").GetString()); Assert.All(transport.Requests, x => Assert.False(x.TryGetProperty("requestType", out _)));
        await using var inspect = database.OpenContext(); Assert.Equal(InvoiceStatus.PAID, (await inspect.Invoices.SingleAsync()).Status);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task VerifiedTerminalFailure_CannotBeRewrittenAsSuccessAndQueryMismatchDoesNotPay()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new MoMoFixture(); await using var api = new PaymentApi(database, transport);
        using var client = api.Client(); using var provider = api.Client(null); var request = Guid.NewGuid(); var intent = await Create(client, invoice.InvoiceId, request);
        transport.WrongAmount = true;
        await Body(await client.PostAsync(IntentPath(intent) + "/refresh", null), HttpStatusCode.BadGateway);
        var failure = MoMoFixture.Ipn(invoice.InvoiceId, intent, request, code: 1006);
        Assert.Equal(HttpStatusCode.NoContent, (await provider.PostAsJsonAsync(IpnPath, failure)).StatusCode);
        await Body(await provider.PostAsJsonAsync(IpnPath, MoMoFixture.Ipn(invoice.InvoiceId, intent, request)), HttpStatusCode.Conflict);
        await using var db = database.OpenContext(); Assert.Equal(PaymentIntentStatus.FAILED, (await db.PaymentIntents.SingleAsync()).Status);
        Assert.Equal(0, (await db.Invoices.SingleAsync()).PaidAmount); Assert.Empty(await db.PaymentTransactions.ToArrayAsync());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task PartialPayment_UsesExactVerifiedOutstandingAttemptThenNewIntentCollectsOnlyRemaining()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new MoMoFixture(); await using var api = new PaymentApi(database, transport); using var client = api.Client(); using var provider = api.Client(null);
        var request = Guid.NewGuid(); var intentId = Guid.NewGuid();
        // Controlled persisted legacy attempt covers 200000. The fixture IPN proves that exact amount.
        // No current API caller overrides remaining money, and no live partial transaction is claimed.
        await using (var db = database.OpenContext())
        {
            db.PaymentIntents.Add(new PaymentIntent { PaymentIntentId = intentId, InvoiceId = invoice.InvoiceId,
                PaymentChannelId = DevelopmentDataSeeder.ChannelId, TenantPaymentConfigurationId = DevelopmentDataSeeder.ConfigurationId,
                DestinationReferenceSnapshot = "FIXTURE", ClientRequestId = request, RequestedAmount = 200000, Currency = "VND",
                Status = PaymentIntentStatus.PENDING, ProviderReference = "BP-" + intentId.ToString("N"),
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NoContent, (await provider.PostAsJsonAsync(IpnPath, MoMoFixture.Ipn(invoice.InvoiceId, intentId, request, 200000))).StatusCode);
        await using (var db = database.OpenContext())
        {
            var row = await db.Invoices.SingleAsync(); Assert.Equal(InvoiceStatus.PARTIALLY_PAID, row.Status); Assert.Equal(200000, row.PaidAmount); Assert.Null(row.PaidAt);
        }
        var next = Guid.NewGuid(); var finalId = await Create(client, invoice.InvoiceId, next);
        Assert.Equal(HttpStatusCode.NoContent, (await provider.PostAsJsonAsync(IpnPath, MoMoFixture.Ipn(invoice.InvoiceId, finalId, next, 300000, 123456790))).StatusCode);
        await using var inspect = database.OpenContext(); Assert.Equal(500000, (await inspect.Invoices.SingleAsync()).PaidAmount);
        Assert.Equal(2, await inspect.PaymentTransactions.CountAsync()); Assert.Equal(2, await inspect.PaymentAllocations.CountAsync());
        Assert.Equal(2, await inspect.OutboxMessages.CountAsync(x => x.EventType == InvoiceEvents.StatusChanged));
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task DuplicateProviderTransaction_OnDifferentIntentAndOverpaymentNeverDoubleAllocates()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new MoMoFixture(); await using var api = new PaymentApi(database, transport);
        using var client = api.Client(); using var provider = api.Client(null); var firstRequest = Guid.NewGuid(); var secondRequest = Guid.NewGuid();
        var one = await Create(client, invoice.InvoiceId, firstRequest); var two = await Create(client, invoice.InvoiceId, secondRequest);
        Assert.Equal(HttpStatusCode.NoContent, (await provider.PostAsJsonAsync(IpnPath, MoMoFixture.Ipn(invoice.InvoiceId, one, firstRequest))).StatusCode);
        await Body(await provider.PostAsJsonAsync(IpnPath, MoMoFixture.Ipn(invoice.InvoiceId, two, secondRequest)), HttpStatusCode.Conflict);
        await Body(await provider.PostAsJsonAsync(IpnPath, MoMoFixture.Ipn(invoice.InvoiceId, two, secondRequest, transId: 999999)), HttpStatusCode.Conflict);
        await AssertOneSettlement(database);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task SettlementFailure_AfterSqlBeforeCommitRollsBackAllFinancialRecordsAndAllowsSafeRetry()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var invoice = await Arrange(database);
        using var transport = new MoMoFixture(); await using var api = new PaymentApi(database, transport); using var payer = api.Client();
        var request = Guid.NewGuid(); var intent = await Create(payer, invoice.InvoiceId, request);
        await using (var db = new BillingPaymentDbContext(new DbContextOptionsBuilder<BillingPaymentDbContext>()
            .UseNpgsql(database.ConnectionString).AddInterceptors(new FailAfterSql()).Options))
        {
            var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
            { ["MoMo:RedirectUrl"] = "https://example.invalid/return", ["MoMo:IpnUrl"] = "https://example.invalid/ipn" }).Build();
            var runtime = new MoMoRuntime(config, new BizConnect.BillingPayment.Infrastructure.Configuration.MoMoConfigurationSource(config));
            var service = new PaymentService(new PaymentStore(db), new BillingActor(), runtime, new MoMoPaymentClient(new HttpClient(transport, false), transport), TimeProvider.System);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.IpnAsync(MoMoFixture.Ipn(invoice.InvoiceId, intent, request), default));
        }
        await using (var db = database.OpenContext())
        {
            Assert.Equal(0, (await db.Invoices.SingleAsync()).PaidAmount); Assert.Empty(await db.PaymentTransactions.ToArrayAsync());
            Assert.Empty(await db.PaymentAllocations.ToArrayAsync()); Assert.Empty(await db.PaymentWebhookEvents.ToArrayAsync());
            Assert.Equal(PaymentIntentStatus.PENDING, (await db.PaymentIntents.SingleAsync()).Status);
            Assert.Equal(2, await db.InvoiceStatusHistories.CountAsync()); Assert.Single(await db.OutboxMessages.ToArrayAsync());
        }
        using var provider = api.Client(null);
        Assert.Equal(HttpStatusCode.NoContent, (await provider.PostAsJsonAsync(IpnPath, MoMoFixture.Ipn(invoice.InvoiceId, intent, request))).StatusCode);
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
                new(BillingApi.TenantA, PayerType.TENANT, BillingApi.TenantA, PayeeType.PLATFORM, null), "VND",
                [new("Platform subscription fixture", 1, 500000, "VND", "PLATFORM_SUBSCRIPTION", Guid.NewGuid())], null, DateTimeOffset.UtcNow, ActorType.SYSTEM, null);
            eventFee = InvoiceRules.CreateDraft(InvoiceSourceType.EVENT_FEE, Guid.NewGuid(),
                new(BillingApi.TenantA, PayerType.COMPANY, Company, PayeeType.TENANT, BillingApi.TenantA), "VND",
                [new("Event fee fixture", 1, 500000, "VND", "EVENT", Guid.NewGuid())], null, DateTimeOffset.UtcNow, ActorType.SYSTEM, null);
            foreignEvent = InvoiceRules.CreateDraft(InvoiceSourceType.EVENT_FEE, Guid.NewGuid(),
                new(BillingApi.TenantB, PayerType.COMPANY, Company, PayeeType.TENANT, BillingApi.TenantB), "VND",
                [new("Foreign event fixture", 1, 500000, "VND", "EVENT", Guid.NewGuid())], null, DateTimeOffset.UtcNow, ActorType.SYSTEM, null);
            foreach (var draft in new[] { platform, eventFee, foreignEvent })
            {
                var issued = InvoiceRules.Transition(draft.Invoice, InvoiceStatus.ISSUED, 0, DateTimeOffset.UtcNow, ActorType.SYSTEM, null, "Fixture issue");
                db.Invoices.Add(draft.Invoice); db.InvoiceLines.AddRange(draft.Lines); db.InvoiceStatusHistories.AddRange(draft.InitialHistory, issued);
            }
            await db.SaveChangesAsync();
        }
        using var transport = new MoMoFixture(); await using var unconfigured = new PaymentApi(database, transport); using var aa = unconfigured.Client("aa-a");
        await Body(await aa.PostAsJsonAsync(CreatePath(platform.Invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        Assert.Empty(transport.Requests);
        await using var api = new PaymentApi(database, transport, settings: new()
        { ["MoMo:PlatformMerchantReference"] = "PLATFORM", ["MoMo:PlatformSecretReference"] = "secret://fixture/platform-momo" });
        using var platformPayer = api.Client("aa-a"); using var companyPayer = api.Client();
        var platformIntent = await Create(platformPayer, platform.Invoice.InvoiceId, Guid.NewGuid());
        await Create(companyPayer, eventFee.Invoice.InvoiceId, Guid.NewGuid());
        await Body(await companyPayer.PostAsJsonAsync(CreatePath(foreignEvent.Invoice.InvoiceId), new { clientRequestId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity);
        await using var inspect = database.OpenContext(); var saved = await inspect.PaymentIntents.SingleAsync(x => x.PaymentIntentId == platformIntent);
        Assert.Null(saved.TenantPaymentConfigurationId); Assert.Equal("PLATFORM", saved.DestinationReferenceSnapshot);
        Assert.Equal(2, transport.Requests.Count); Assert.Contains(transport.Requests, x => x.GetProperty("partnerCode").GetString() == "PLATFORM");
    }

    private static async Task AssertOneSettlement(TestDatabase database)
    {
        await using var db = database.OpenContext();
        Assert.Single(await db.PaymentTransactions.ToArrayAsync()); Assert.Single(await db.PaymentAllocations.ToArrayAsync());
        Assert.Single(await db.PaymentWebhookEvents.ToArrayAsync()); Assert.Equal(500000, (await db.Invoices.SingleAsync()).PaidAmount);
        Assert.Equal(1, await db.InvoiceStatusHistories.CountAsync(x => x.ToStatus == InvoiceStatus.PAID));
        Assert.Equal(1, await db.OutboxMessages.CountAsync(x => x.EventType == InvoiceEvents.StatusChanged));
    }
    private sealed class FailAfterSql : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default) =>
            throw new InvalidOperationException("Controlled SQL-before-commit rollback");
    }
}
