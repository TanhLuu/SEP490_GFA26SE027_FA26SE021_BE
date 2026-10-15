using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Security.Cryptography;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class MembershipFeePolicyTests(PostgreSqlFixture fixture)
{
    private const string Scope = "billing.membership-fee.policy.read";
    private const string Route = "/api/internal/billing/membership-fee-policy";
    private static string Path(Guid tenant, Guid package) => $"{Route}?tenantId={tenant:D}&membershipPackageId={package:D}";
    private static async Task<JsonElement> Body(HttpResponseMessage response, HttpStatusCode expected)
    {
        using (response)
        {
            Assert.Equal(expected, response.StatusCode);
            return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());
        }
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
    private static ChargeRule Rule(Guid tenant, Guid package, DateTimeOffset from, DateTimeOffset? to = null,
        ActiveStatus status = ActiveStatus.ACTIVE, ChargeType type = ChargeType.MEMBERSHIP_FEE) => new()
    {
        ChargeRuleId = Guid.NewGuid(), TenantId = tenant, SourceRefId = package, ChargeType = type,
        Amount = 500000m, BillingCycle = BillingCycle.ONE_TIME, Status = status,
        EffectiveFrom = from, EffectiveTo = to, CreatedAt = from
    };
    private static async Task NoFinancialWrites(TestDatabase database)
    {
        foreach (var table in new[] { "Invoice", "InvoiceLine", "InvoiceStatusHistory", "PaymentIntent", "PaymentTransaction",
            "PaymentAllocation", "Receipt", "InboxMessage", "OutboxMessage", "TenantPaymentConfiguration" })
            Assert.Equal(0L, await database.ScalarAsync<long>($"SELECT count(*) FROM \"{table}\""));
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task PolicyAuthorization_UsesRealJwtNarrowScopeTenantRestrictionAndPreservesPublicUserBoundary()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        using var keys = new ServiceTokens(); using var transport = new PayOsFixture();
        await using var api = new PaymentApi(database, transport, keys);
        var package = Guid.NewGuid(); var path = Path(BillingApi.TenantA, package);
        using var allowed = api.Client(keys.Token(scope: Scope));
        await Body(await allowed.GetAsync(path), HttpStatusCode.OK);
        Assert.Equal(MembershipFeePolicyService.ReadScope, Scope);
        using var tenantAllowed = api.Client(keys.Token(scope: Scope, tenant: BillingApi.TenantA));
        await Body(await tenantAllowed.GetAsync(path), HttpStatusCode.OK);
        foreach (var token in new[] { keys.Token(), keys.Token(scope: "billing.membership-fee.create"),
            keys.Token(scope: "billing.membership-fee.read"), keys.Token(scope: Scope, service: "other-service"),
            keys.Token(scope: Scope, tenant: BillingApi.TenantB) })
        {
            using var denied = api.Client(token);
            await Body(await denied.GetAsync(path), HttpStatusCode.Forbidden);
        }
        using var otherKey = RSA.Create(2048);
        foreach (var token in new[] { keys.Token(scope: Scope, signer: otherKey), keys.Token(scope: Scope, keyId: "wrong-kid"),
            keys.Token(scope: Scope, issuer: "wrong-issuer"), keys.Token(scope: Scope, audience: "wrong-audience"),
            keys.Token(scope: Scope, age: -600), keys.Token(scope: Scope, age: 300), "fake-token" })
        {
            using var invalid = api.Client(token);
            await Body(await invalid.GetAsync(path), HttpStatusCode.Unauthorized);
        }
        using var anonymous = api.Client(null);
        await Body(await anonymous.GetAsync(path), HttpStatusCode.Unauthorized);
        foreach (var header in new[] { "X-Service", "X-Service-Name", "X-Role", "X-User-Id", "X-Tenant-Id" })
            anonymous.DefaultRequestHeaders.Add(header, "company-membership-service");
        await Body(await anonymous.GetAsync(path), HttpStatusCode.Unauthorized);
        // AA end-user identity cannot replace service trust, and service trust cannot impersonate AA.
        using var aa = api.Client("aa-a");
        await Body(await aa.GetAsync(path), HttpStatusCode.Unauthorized);
        var publicPath = "/api/billing/charge-rules?tenantId=" + BillingApi.TenantA;
        await Body(await aa.GetAsync(publicPath), HttpStatusCode.OK);
        await Body(await aa.GetAsync("/api/billing/charge-rules?tenantId=" + BillingApi.TenantB), HttpStatusCode.Forbidden);
        await Body(await allowed.GetAsync(publicPath), HttpStatusCode.Unauthorized);
        foreach (var user in new[] { "sa", "bo", "custom" })
        {
            using var deniedUser = api.Client(user);
            await Body(await deniedUser.GetAsync(publicPath), HttpStatusCode.Forbidden);
        }
        await using var closed = new PaymentApi(database, transport, settings: new()
        {
            ["BillingServiceAuthentication:Issuer"] = null, ["BillingServiceAuthentication:KeyId"] = null,
            ["BillingServiceAuthentication:PublicKeyPem"] = null
        });
        using var unconfigured = closed.Client(keys.Token(scope: Scope));
        var failure = await Body(await unconfigured.GetAsync(path), HttpStatusCode.ServiceUnavailable);
        Assert.Equal("TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED", failure.GetProperty("code").GetString());
        await using var runtime = new BillingApi(database, controlledIdentity: false);
        using var realUser = runtime.Client("opaque-user-probe");
        await Body(await realUser.GetAsync(publicPath), HttpStatusCode.ServiceUnavailable);
        await NoFinancialWrites(database);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task PolicyResolution_FiltersAtServerUtcMinimizesResponseAndNeverWritesFinancialFacts()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        using var keys = new ServiceTokens(); using var transport = new PayOsFixture();
        await using var api = new PaymentApi(database, transport, keys);
        var now = new DateTimeOffset(2035, 1, 1, 12, 0, 0, TimeSpan.Zero);
        await using var host = api.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>(); services.AddSingleton<TimeProvider>(new FixedClock(now));
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", keys.Token(scope: Scope));
        var package = Guid.NewGuid(); var path = Path(BillingApi.TenantA, package);
        var zero = await Body(await client.GetAsync(path), HttpStatusCode.OK);
        Check(zero, false, null);
        await using (var db = database.OpenContext())
        {
            db.ChargeRules.AddRange(
                Rule(BillingApi.TenantA, package, now.AddDays(-1), status: ActiveStatus.INACTIVE),
                Rule(BillingApi.TenantA, package, now.AddSeconds(1)),
                Rule(BillingApi.TenantA, package, now.AddDays(-1), now.AddSeconds(-1)),
                Rule(BillingApi.TenantA, package, now.AddDays(-1), now), // Exclusive end boundary.
                Rule(BillingApi.TenantB, package, now.AddDays(-1)),
                Rule(BillingApi.TenantA, Guid.NewGuid(), now.AddDays(-1)),
                Rule(BillingApi.TenantA, package, now.AddDays(-1), type: ChargeType.EVENT_FEE));
            await db.SaveChangesAsync();
        }
        Check(await Body(await client.GetAsync(path), HttpStatusCode.OK), false, null);
        var active = Rule(BillingApi.TenantA, package, now); // Inclusive start boundary.
        string before;
        await using (var db = database.OpenContext())
        {
            db.ChargeRules.Add(active); await db.SaveChangesAsync();
            before = JsonSerializer.Serialize(await db.ChargeRules.AsNoTracking().OrderBy(x => x.ChargeRuleId).ToArrayAsync());
        }
        Check(await Body(await client.GetAsync(path), HttpStatusCode.OK), true, active.ChargeRuleId);
        foreach (var extra in new[] { "effectiveAt=2000-01-01T00:00:00Z", "chargeType=PLATFORM_SUBSCRIPTION", "amount=0", "currency=VND",
            "provider=PAYOS", "status=INACTIVE", "tenantId=" + BillingApi.TenantA })
            await Body(await client.GetAsync(path + "&" + extra), HttpStatusCode.BadRequest);
        foreach (var invalid in new[] { Route, Path(Guid.Empty, package), Path(BillingApi.TenantA, Guid.Empty),
            Route + "?tenantId=invalid&membershipPackageId=" + package })
            await Body(await client.GetAsync(invalid), HttpStatusCode.BadRequest);
        await using (var db = database.OpenContext())
            Assert.Equal(before, JsonSerializer.Serialize(await db.ChargeRules.AsNoTracking().OrderBy(x => x.ChargeRuleId).ToArrayAsync()));
        await NoFinancialWrites(database);

        void Check(JsonElement body, bool required, Guid? id)
        {
            Assert.Equal(new[] { "chargeRuleId", "evaluatedAt", "feeRequired" }, body.EnumerateObject().Select(x => x.Name).OrderBy(x => x).ToArray());
            Assert.Equal(required, body.GetProperty("feeRequired").GetBoolean());
            if (id is null) Assert.Equal(JsonValueKind.Null, body.GetProperty("chargeRuleId").ValueKind);
            else Assert.Equal(id, body.GetProperty("chargeRuleId").GetGuid());
            Assert.Equal(now, body.GetProperty("evaluatedAt").GetDateTimeOffset());
        }
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task MultipleApplicableRules_FailClosedWithConflictAndNoFinancialSideEffects()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        using var keys = new ServiceTokens(); using var transport = new PayOsFixture();
        await using var api = new PaymentApi(database, transport, keys);
        var package = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        // Test-only direct persistence simulates legacy/corrupt overlap; public writers retain overlap protection.
        await using (var db = database.OpenContext())
        {
            db.ChargeRules.AddRange(Rule(BillingApi.TenantA, package, now.AddDays(-1)), Rule(BillingApi.TenantA, package, now.AddDays(-2)));
            await db.SaveChangesAsync();
        }
        using var client = api.Client(keys.Token(scope: Scope));
        var body = await Body(await client.GetAsync(Path(BillingApi.TenantA, package)), HttpStatusCode.Conflict);
        Assert.Equal("AMBIGUOUS_MEMBERSHIP_CHARGE_RULE", body.GetProperty("code").GetString());
        Assert.False(body.TryGetProperty("feeRequired", out _));
        await using (var db = database.OpenContext()) Assert.Equal(2, await db.ChargeRules.CountAsync());
        await NoFinancialWrites(database);
    }
}
