using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using BizConnect.BillingPayment.Infrastructure.Invoices;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Infrastructure.Payments;
using System.Reflection;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class InvoiceWorkflowTests(PostgreSqlFixture fixture)
{
    private const string Internal = "/api/internal/billing/membership-fee-invoices";
    private const string Invoices = "/api/billing/invoices";
    private static MembershipFeeInvoiceRequestV1 Request(Guid? source = null, Guid? company = null, Guid? tenant = null, Guid? package = null, DateTimeOffset? due = null) =>
        new() { MembershipFeeObligationId = source ?? Guid.NewGuid(), TenantId = tenant ?? BillingApi.TenantA,
            CompanyId = company ?? Guid.Parse("51050000-0000-0000-0000-000000006001"), MembershipPackageId = package ?? BillingTestData.PackageId,
            DueAt = due ?? new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero) };
    private static async Task<JsonElement> Body(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }
    private static async Task Seed(TestDatabase database)
    { await using var db = database.OpenContext(); await new BillingTestData(db).SeedAsync(true, true, default); }
    private static string Scope(string path, Guid? tenant = null) => path + "?tenantId=" + (tenant ?? BillingApi.TenantA);
    private static InvoiceService Service(BillingPaymentDbContext db)
    {
        var user = new BillingActor(); user.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", BillingApi.TenantA));
        var caller = new BillingServiceActor(); caller.SetVerifiedIdentity(new("company-membership-service", null, ["billing.membership-fee.create", "billing.membership-fee.read"]));
        // Cancellation now closes receivable payment attempts in the same transaction.
        // This rollback fixture has no attempts; any accidental provider call must fail.
        var payments = new PaymentService(new PaymentStore(db), user,
            DispatchProxy.Create<IPayOsRuntime, RejectProviderCall>(),
            DispatchProxy.Create<IPayOsClient, RejectProviderCall>(), TimeProvider.System);
        return new(new InvoiceStore(db), user, caller, TimeProvider.System, payments);
    }

    public class RejectProviderCall : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException("This fixture must not call a payment provider.");
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task MembershipContract_ResolvesSnapshotRetriesAndConflictsWithoutDuplicatingFacts()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await Seed(database);
        await using var api = new BillingApi(database); using var service = api.Client("company-service");
        var request = Request(due: DateTimeOffset.UtcNow.AddDays(1).AddTicks(7));
        var created = await Body(await service.PostAsJsonAsync(Internal, request), HttpStatusCode.Created);
        var id = created.GetProperty("invoiceId").GetGuid();
        Assert.Equal("ISSUED", created.GetProperty("status").GetString()); Assert.Equal(0m, created.GetProperty("paidAmount").GetDecimal());
        Assert.Equal(500000m, created.GetProperty("totalAmount").GetDecimal()); Assert.False(created.TryGetProperty("currency", out _));
        Assert.Equal("COMPANY", created.GetProperty("payerType").GetString()); Assert.Equal(request.CompanyId, created.GetProperty("payerId").GetGuid());
        Assert.Equal("TENANT", created.GetProperty("payeeType").GetString()); Assert.Equal(request.TenantId, created.GetProperty("payeeId").GetGuid());
        Assert.Equal("MEMBERSHIP_FEE", created.GetProperty("sourceType").GetString()); Assert.Equal(request.MembershipFeeObligationId, created.GetProperty("sourceId").GetGuid());
        Assert.NotEqual(default, created.GetProperty("issuedAt").GetDateTimeOffset());
        var retry = await Body(await service.PostAsJsonAsync(Internal, request), HttpStatusCode.OK);
        Assert.Equal(id, retry.GetProperty("invoiceId").GetGuid());
        foreach (var conflict in new[] {
            Request(request.MembershipFeeObligationId, company: Guid.NewGuid(), due: request.DueAt),
            Request(request.MembershipFeeObligationId, tenant: BillingApi.TenantB, due: request.DueAt),
            Request(request.MembershipFeeObligationId, package: Guid.NewGuid(), due: request.DueAt),
            Request(request.MembershipFeeObligationId, due: request.DueAt.AddDays(1)) })
            await Body(await service.PostAsJsonAsync(Internal, conflict), HttpStatusCode.Conflict);
        using var aa = api.Client();
        var detail = await Body(await aa.GetAsync(Invoices + "/" + id), HttpStatusCode.OK);
        Assert.Single(detail.GetProperty("lines").EnumerateArray()); var history = detail.GetProperty("history").EnumerateArray().ToArray();
        Assert.Equal(2, history.Length); Assert.Equal(JsonValueKind.Null, history[0].GetProperty("fromStatus").ValueKind);
        Assert.Equal("DRAFT", history[0].GetProperty("toStatus").GetString()); Assert.Equal("ISSUED", history[1].GetProperty("toStatus").GetString());
        Assert.All(history, x => Assert.Equal("SYSTEM", x.GetProperty("changedByType").GetString()));
        var line = detail.GetProperty("lines")[0]; Assert.Equal(1, line.GetProperty("quantity").GetDecimal());
        Assert.Equal("CHARGE_RULE", line.GetProperty("sourceType").GetString()); Assert.Equal(BillingTestData.MembershipRuleId, line.GetProperty("sourceId").GetGuid());
        await using (var db = database.OpenContext())
        {
            Assert.Equal(1, await db.Invoices.CountAsync()); Assert.Equal(1, await db.InvoiceLines.CountAsync());
            Assert.Equal(2, await db.InvoiceStatusHistories.CountAsync());
            var outgoing = Assert.Single(await db.OutboxMessages.ToArrayAsync());
            Assert.Equal(InvoiceEvents.MembershipIssued, outgoing.EventType); Assert.Equal(1, outgoing.PayloadVersion);
            Assert.Equal(OutboxStatus.PENDING, outgoing.Status); Assert.Null(outgoing.PublishedAt); Assert.Equal(0, outgoing.RetryCount);
            var payload = JsonSerializer.Deserialize<JsonElement>(outgoing.Payload);
            Assert.Equal(request.MembershipFeeObligationId, payload.GetProperty("membershipFeeObligationId").GetGuid());
            Assert.Equal(request.CompanyId, payload.GetProperty("companyId").GetGuid());
            Assert.Equal(500000m, payload.GetProperty("totalAmount").GetDecimal());
            Assert.DoesNotContain("secret", outgoing.Payload, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("chargeRule", outgoing.Payload, StringComparison.OrdinalIgnoreCase);
            var rule = await db.ChargeRules.SingleAsync(x => x.ChargeRuleId == BillingTestData.MembershipRuleId);
            rule.Status = ActiveStatus.INACTIVE; await db.SaveChangesAsync();
            db.ChargeRules.Add(new ChargeRule { ChargeRuleId = Guid.NewGuid(), TenantId = BillingApi.TenantA, ChargeType = ChargeType.MEMBERSHIP_FEE,
                SourceRefId = BillingTestData.PackageId, Amount = 800000, BillingCycle = BillingCycle.YEARLY,
                EffectiveFrom = DateTimeOffset.UtcNow.AddDays(-1), Status = ActiveStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        var old = await Body(await service.PostAsJsonAsync(Internal, request), HttpStatusCode.OK);
        Assert.Equal(500000m, old.GetProperty("totalAmount").GetDecimal());
        var renewal = await Body(await service.PostAsJsonAsync(Internal, Request(due: request.DueAt)), HttpStatusCode.Created);
        Assert.NotEqual(id, renewal.GetProperty("invoiceId").GetGuid()); Assert.Equal(800000m, renewal.GetProperty("totalAmount").GetDecimal());
        await Body(await aa.GetAsync(Scope(Invoices) + "&sourceType=MEMBERSHIP_FEE&sourceId=" + request.MembershipFeeObligationId + "&payerType=COMPANY&payerId=" + request.CompanyId + "&status=ISSUED"), HttpStatusCode.OK);
        var sourceDetail = await Body(await aa.GetAsync(Invoices + "/by-source/MEMBERSHIP_FEE/" + request.MembershipFeeObligationId), HttpStatusCode.OK);
        Assert.Equal(id, sourceDetail.GetProperty("invoice").GetProperty("invoiceId").GetGuid());
        await using var inspect = database.OpenContext();
        Assert.Equal(2, await inspect.Invoices.CountAsync()); Assert.Equal(2, await inspect.OutboxMessages.CountAsync());
        Assert.Equal(500000m, (await inspect.Invoices.SingleAsync(x => x.InvoiceId == id)).TotalAmount);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task ConcurrentSourceRetries_AcrossIndependentHostsCreateExactlyOneInvoice()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await Seed(database);
        await using var first = new BillingApi(database); await using var second = new BillingApi(database);
        using var one = first.Client("company-service"); using var two = second.Client("company-service");
        var request = Request();
        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(n => (n % 2 == 0 ? one : two).PostAsJsonAsync(Internal, request)));
        Assert.Equal(1, responses.Count(x => x.StatusCode == HttpStatusCode.Created));
        Assert.Equal(11, responses.Count(x => x.StatusCode == HttpStatusCode.OK));
        var results = await Task.WhenAll(responses.Select(x => Body(x, x.StatusCode))); Assert.Single(results.Select(x => x.GetProperty("invoiceId").GetGuid()).Distinct());
        await using var db = database.OpenContext();
        Assert.Equal(1, await db.Invoices.CountAsync(x => x.SourceType == InvoiceSourceType.MEMBERSHIP_FEE && x.SourceId == request.MembershipFeeObligationId));
        Assert.Equal(1, await db.InvoiceLines.CountAsync()); Assert.Equal(2, await db.InvoiceStatusHistories.CountAsync());
        Assert.Equal(1, await db.OutboxMessages.CountAsync()); Assert.False(db.Database.HasPendingModelChanges());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task MissingAmbiguousPricesAndInjectedAfterSqlFailure_DoNotLeaveFinancialRecords()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await Seed(database);
        await using var api = new BillingApi(database); using var client = api.Client("company-service");
        foreach (var invalid in new[] { Request(package: Guid.NewGuid()), Request(tenant: BillingApi.TenantB) })
        {
            var result = await Body(await client.PostAsJsonAsync(Internal, invalid), HttpStatusCode.UnprocessableEntity);
            Assert.Equal("MEMBERSHIP_CHARGE_RULE_NOT_AVAILABLE", result.GetProperty("code").GetString());
        }
        await using (var db = database.OpenContext())
        {
            var original = await db.ChargeRules.SingleAsync(x => x.ChargeRuleId == BillingTestData.MembershipRuleId);
            db.ChargeRules.Add(new ChargeRule { ChargeRuleId = Guid.NewGuid(), TenantId = original.TenantId, ChargeType = original.ChargeType,
                SourceRefId = original.SourceRefId, Amount = 999999, BillingCycle = original.BillingCycle,
                EffectiveFrom = original.EffectiveFrom, Status = ActiveStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(); // Simulate legacy/corrupt data bypassing the Phase 2 application.
        }
        var ambiguous = await Body(await client.PostAsJsonAsync(Internal, Request()), HttpStatusCode.Conflict);
        Assert.Equal("AMBIGUOUS_MEMBERSHIP_CHARGE_RULE", ambiguous.GetProperty("code").GetString());
        await using (var db = database.OpenContext())
        {
            var extra = await db.ChargeRules.SingleAsync(x => x.ChargeRuleId != BillingTestData.MembershipRuleId && x.ChargeType == ChargeType.MEMBERSHIP_FEE);
            extra.Status = ActiveStatus.INACTIVE; await db.SaveChangesAsync();
        }
        var options = new DbContextOptionsBuilder<BillingPaymentDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(new FailAfterSave()).Options;
        await using (var failing = new BillingPaymentDbContext(options))
            await Assert.ThrowsAsync<InvalidOperationException>(() => Service(failing).CreateMembershipAsync(Request(), default));
        await using (var db = database.OpenContext())
        {
            Assert.Equal(0, await db.Invoices.CountAsync()); Assert.Equal(0, await db.InvoiceLines.CountAsync());
            Assert.Equal(0, await db.InvoiceStatusHistories.CountAsync()); Assert.Equal(0, await db.OutboxMessages.CountAsync());
        }
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task LifecycleActions_WriteAtomicHistoryEventsProtectVersionsAndPaidFacts()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        InvoiceDraft draft;
        await using (var db = database.OpenContext())
        {
            draft = InvoiceRules.CreateDraft(InvoiceSourceType.EVENT_FEE, Guid.NewGuid(), new(BillingApi.TenantA, PayerType.COMPANY, Guid.NewGuid(), PayeeType.TENANT, BillingApi.TenantA), [new("Event snapshot", 2, 150000m, "EVENT_FEE", Guid.NewGuid())], DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow, ActorType.SYSTEM, null);
            db.Invoices.Add(draft.Invoice); db.InvoiceLines.AddRange(draft.Lines); db.InvoiceStatusHistories.Add(draft.InitialHistory); await db.SaveChangesAsync();
        }
        await using var api = new BillingApi(database); using var aa = api.Client(); var id = draft.Invoice.InvoiceId;
        var issue = await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + id + "/issue"), new { version = 0 }), HttpStatusCode.OK);
        Assert.Equal(1L, issue.GetProperty("version").GetInt64()); Assert.Equal("ISSUED", issue.GetProperty("status").GetString());
        await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + id + "/void"), new { version = 0 }), HttpStatusCode.Conflict);
        await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + id + "/issue"), new { version = 1 }), HttpStatusCode.Conflict);
        var beforeRollback = await Body(await aa.GetAsync(Invoices + "/" + id), HttpStatusCode.OK);
        var failOptions = new DbContextOptionsBuilder<BillingPaymentDbContext>().UseNpgsql(database.ConnectionString).AddInterceptors(new FailAfterSave()).Options;
        await using (var failing = new BillingPaymentDbContext(failOptions))
            await Assert.ThrowsAsync<InvalidOperationException>(() => Service(failing).ActAsync(BillingApi.TenantA, id, InvoiceStatus.VOID, new() { Version = 1 }, default));
        await using (var db = database.OpenContext())
        {
            Assert.Equal(InvoiceStatus.ISSUED, (await db.Invoices.SingleAsync()).Status);
            Assert.Equal(2, await db.InvoiceStatusHistories.CountAsync()); Assert.Equal(1, await db.OutboxMessages.CountAsync());
            Assert.Equal(300000m, (await db.InvoiceLines.SingleAsync()).Amount);
        }
        var cancellations = await Task.WhenAll(
            aa.PostAsJsonAsync(Scope(Invoices + "/" + id + "/void"), new { version = 1 }),
            aa.PostAsJsonAsync(Scope(Invoices + "/" + id + "/void"), new { version = 1 }));
        Assert.Single(cancellations, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(cancellations, response => response.StatusCode == HttpStatusCode.Conflict);
        var voided = await Body(cancellations.Single(response => response.StatusCode == HttpStatusCode.OK), HttpStatusCode.OK);
        Assert.Equal(2L, voided.GetProperty("version").GetInt64()); Assert.Equal("VOID", voided.GetProperty("status").GetString());
        await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + id + "/issue"), new { version = 2 }), HttpStatusCode.Conflict);
        await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + id + "/void"), new { }), HttpStatusCode.BadRequest);
        await using (var db = database.OpenContext())
        {
            var rows = await db.InvoiceStatusHistories.OrderBy(x => x.ChangedAt).ToArrayAsync();
            Assert.Equal(3, rows.Length); Assert.All(rows.Skip(1), x => { Assert.Equal(ActorType.ACCOUNT, x.ChangedByType); Assert.NotNull(x.ChangedById); });
            var events = await db.OutboxMessages.ToArrayAsync(); Assert.Equal(2, events.Length);
            Assert.All(events, x => { Assert.Equal(OutboxStatus.PENDING, x.Status); Assert.Equal(1, x.PayloadVersion); Assert.Equal(InvoiceEvents.StatusChanged, x.EventType); });
            var payload = JsonSerializer.Deserialize<JsonElement>(events[0].Payload);
            Assert.Equal(id, payload.GetProperty("invoiceId").GetGuid()); Assert.True(payload.TryGetProperty("fromStatus", out _));
        }
        await Seed(database); using var caller = api.Client("company-service");
        var future = await Body(await caller.PostAsJsonAsync(Internal, Request(due: DateTimeOffset.UtcNow.AddDays(1))), HttpStatusCode.Created);
        var futureId = future.GetProperty("invoiceId").GetGuid();
        await using (var db = database.OpenContext())
        {
            // Current persistence allows only full settlement, never a fabricated partial payment.
            var paid = await db.Invoices.SingleAsync(x => x.InvoiceId == futureId); paid.PaidAmount = paid.TotalAmount; paid.Status = InvoiceStatus.PAID; paid.PaidAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync();
        }
        await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + futureId + "/void"), new { version = 1 }), HttpStatusCode.Conflict);
        // Stale direct EF writer remains protected independently of the application advisory lock.
        await using var first = database.OpenContext(); await using var second = database.OpenContext();
        var winner = await first.Invoices.SingleAsync(x => x.InvoiceId == futureId); var stale = await second.Invoices.SingleAsync(x => x.InvoiceId == futureId);
        winner.UpdatedAt = DateTimeOffset.UtcNow; await first.SaveChangesAsync();
        stale.UpdatedAt = DateTimeOffset.UtcNow.AddSeconds(1);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task InvoiceApiAuthorization_IsScopedAndInternalEndpointRequiresVerifiedService()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await Seed(database);
        await using var api = new BillingApi(database); var request = Request();
        using var caller = api.Client("company-service");
        var issued = await Body(await caller.PostAsJsonAsync(Internal, request), HttpStatusCode.Created); var id = issued.GetProperty("invoiceId").GetGuid();
        foreach (var handle in new string?[] { null, "aa-a", "sa", "bo", "invalid" })
        { using var user = api.Client(handle); await Body(await user.PostAsJsonAsync(Internal, request), HttpStatusCode.Unauthorized); }
        using (var other = api.Client("other-service")) await Body(await other.PostAsJsonAsync(Internal, request), HttpStatusCode.Forbidden);
        using (var scoped = api.Client("company-service-a")) await Body(await scoped.PostAsJsonAsync(Internal, Request(tenant: BillingApi.TenantB)), HttpStatusCode.Forbidden);
        using (var anonymous = api.Client(null))
        {
            anonymous.DefaultRequestHeaders.Add("X-User-Id", Guid.NewGuid().ToString()); anonymous.DefaultRequestHeaders.Add("X-Role", "SUPER_ADMIN");
            anonymous.DefaultRequestHeaders.Add("X-Tenant-Id", BillingApi.TenantA.ToString());
            await Body(await anonymous.PostAsJsonAsync(Internal, request), HttpStatusCode.Unauthorized);
            await Body(await anonymous.GetAsync(Invoices + "/" + id), HttpStatusCode.Unauthorized);
        }
        foreach (var handle in new[] { "bo", "custom" })
        { using var denied = api.Client(handle); await Body(await denied.GetAsync(Invoices + "/" + id), HttpStatusCode.Forbidden); }
        using (var otherTenant = api.Client("aa-b"))
        {
            await Body(await otherTenant.GetAsync(Invoices + "/" + id), HttpStatusCode.NotFound);
            await Body(await otherTenant.GetAsync(Scope(Invoices + "/" + id)), HttpStatusCode.Forbidden);
            await Body(await otherTenant.PostAsJsonAsync(Scope(Invoices + "/" + id + "/void", BillingApi.TenantB), new { version = 0 }), HttpStatusCode.NotFound);
        }
        using (var sa = api.Client("sa"))
        {
            await Body(await sa.GetAsync(Invoices + "/" + id), HttpStatusCode.OK); var list = await Body(await sa.GetAsync(Invoices), HttpStatusCode.OK);
            Assert.Equal(1, list.GetProperty("total").GetInt32());
            await Body(await sa.PostAsJsonAsync(Scope(Invoices + "/" + id + "/void"), new { version = 0 }), HttpStatusCode.Forbidden);
        }
        using (var aa = api.Client())
        {
            await Body(await aa.GetAsync(Invoices + "?pageSize=101"), HttpStatusCode.BadRequest);
            await Body(await aa.GetAsync(Invoices + "?sourceType=B2B_ORDER"), HttpStatusCode.BadRequest);
            await Body(await aa.GetAsync(Invoices + "/" + Guid.NewGuid()), HttpStatusCode.NotFound);
            await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + id + "/void"), new { version = 0, status = "PAID" }), HttpStatusCode.BadRequest);
            var arbitrary = await aa.PatchAsync(Scope(Invoices + "/" + id), JsonContent.Create(new { status = "PAID" })); Assert.Equal(HttpStatusCode.MethodNotAllowed, arbitrary.StatusCode);
        }
        // Legacy price is owner-resolved; an amount without a package-version snapshot cannot override it.
        var immutable = await Body(await caller.PostAsJsonAsync(Internal, new { request.MembershipFeeObligationId, request.TenantId, request.CompanyId, request.MembershipPackageId, request.DueAt, amount = 1 }), HttpStatusCode.OK);
        Assert.Equal(500000m,immutable.GetProperty("totalAmount").GetDecimal());
        await Body(await caller.PostAsJsonAsync(Internal, new { request.MembershipFeeObligationId, request.TenantId, request.CompanyId, request.MembershipPackageId, request.DueAt, payeeType = "PLATFORM" }), HttpStatusCode.BadRequest);
        await Body(await caller.PostAsJsonAsync(Internal, Request(source: Guid.Empty)), HttpStatusCode.BadRequest);
        await using var runtime = new BillingApi(database, controlledIdentity: false); using var unconfigured = runtime.Client("opaque-service-token-must-not-leak");
        var blocked = await Body(await unconfigured.PostAsJsonAsync(Internal, request), HttpStatusCode.ServiceUnavailable);
        Assert.Equal("TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED", blocked.GetProperty("code").GetString());
        Assert.DoesNotContain("opaque-service-token-must-not-leak", blocked.ToString());
        Assert.Equal(HttpStatusCode.OK, (await unconfigured.GetAsync("/health")).StatusCode);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task DraftAdministration_ValidatesTotalsPreservesCreationHistoryAndIssuesMembershipEvent()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        InvoiceDraft membership; InvoiceDraft platform;
        await using (var db = database.OpenContext())
        {
            membership = InvoiceRules.CreateDraft(InvoiceSourceType.MEMBERSHIP_FEE, Guid.NewGuid(),
                new(BillingApi.TenantA, PayerType.COMPANY, Guid.NewGuid(), PayeeType.TENANT, BillingApi.TenantA),
                [new("Membership Fee snapshot", 1, 100, "CHARGE_RULE", Guid.NewGuid())], null, DateTimeOffset.UtcNow, ActorType.SYSTEM, null);
            platform = InvoiceRules.CreateDraft(InvoiceSourceType.PLATFORM_SUBSCRIPTION, Guid.NewGuid(),
                new(BillingApi.TenantA, PayerType.TENANT, BillingApi.TenantA, PayeeType.PLATFORM, null),
                [new("Platform subscription snapshot", 1, 200, "PLATFORM_SUBSCRIPTION", Guid.NewGuid())], null, DateTimeOffset.UtcNow, ActorType.SYSTEM, null);
            foreach (var draft in new[] { membership, platform })
            { db.Invoices.Add(draft.Invoice); db.InvoiceLines.AddRange(draft.Lines); db.InvoiceStatusHistories.Add(draft.InitialHistory); }
            // Keep the header's discount invariant valid while making it disagree with its line sum.
            membership.Invoice.Subtotal = membership.Invoice.TotalAmount = 1; await db.SaveChangesAsync();
        }
        await using var api = new BillingApi(database); using var aa = api.Client();
        await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + membership.Invoice.InvoiceId + "/issue"), new { version = 0 }), HttpStatusCode.Conflict);
        await using (var db = database.OpenContext())
        {
            Assert.Equal(0, await db.OutboxMessages.CountAsync()); Assert.Equal(2, await db.InvoiceStatusHistories.CountAsync());
            var draft = await db.Invoices.SingleAsync(x => x.InvoiceId == membership.Invoice.InvoiceId);
            draft.TotalAmount = draft.Subtotal = await db.InvoiceLines.Where(x=>x.InvoiceId==draft.InvoiceId).SumAsync(x=>x.Amount); await db.SaveChangesAsync();
        }
        await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + membership.Invoice.InvoiceId + "/issue"), new { version = 1 }), HttpStatusCode.OK);
        await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + membership.Invoice.InvoiceId + "/issue"), new { version = 2 }), HttpStatusCode.Conflict);
        await Body(await aa.PostAsJsonAsync(Scope(Invoices + "/" + platform.Invoice.InvoiceId + "/void"), new { version = 0 }), HttpStatusCode.Forbidden);
        await using var inspect = database.OpenContext();
        Assert.Equal(InvoiceStatus.DRAFT, (await inspect.Invoices.SingleAsync(x => x.InvoiceId == platform.Invoice.InvoiceId)).Status);
        Assert.Equal(InvoiceStatus.ISSUED, (await inspect.Invoices.SingleAsync(x => x.InvoiceId == membership.Invoice.InvoiceId)).Status);
        Assert.Equal(3, await inspect.InvoiceStatusHistories.CountAsync());
        Assert.Equal(1, await inspect.OutboxMessages.CountAsync(x => x.EventType == InvoiceEvents.MembershipIssued));
        Assert.Equal(1, await inspect.OutboxMessages.CountAsync(x => x.EventType == InvoiceEvents.StatusChanged));
    }
    private sealed class FailAfterSave : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Controlled fixture failure after SQL before commit");
    }
}
