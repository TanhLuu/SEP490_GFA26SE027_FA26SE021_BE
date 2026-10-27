using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class AiEntitlementTests
{
    private static IConfiguration Config(Dictionary<string, string?>? extra = null) =>
        new ConfigurationBuilder().AddInMemoryCollection(extra ?? new()).Build();
    private static PlatformTenantDbContext Open(string connection) => new(
        new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(connection).Options);

    private static async Task<(Tenant Tenant, TenantSubscription Term, FeatureDefinition Feature)> Seed(
        PlatformTenantDbContext db, DateTimeOffset at, bool baseline)
    {
        var feature = FeatureDefinition.Create(AiEntitlementSync.FeatureCode, "Provider-backed AI access", null, CatalogStatus.ACTIVE);
        var quota = await db.QuotaDefinitions.SingleOrDefaultAsync(q => q.Code == "AI_QUESTIONS_PER_MEMBER_MONTH") ?? QuotaDefinition.Create("AI_QUESTIONS_PER_MEMBER_MONTH", "Questions", "questions", null);
        if(db.Entry(quota).State==EntityState.Detached) db.QuotaDefinitions.Add(quota);
        var plan = PlatformPlan.Create("EXPLICIT_" + Guid.NewGuid().ToString("N"), "Explicit test configuration", null, CatalogStatus.ACTIVE, at);
        var version = PlanVersion.Create(plan.PlanId, 1, 1, BillingPeriod.MONTHLY, at.AddDays(-1), null, at,
            baseline ? [feature.FeatureId] : [], baseline ? [(quota.QuotaId, 100m)] : []);
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "AI_" + Guid.NewGuid().ToString("N"), "AI fixture", Guid.NewGuid(), at);
        tenant.StartProvisioning(at); tenant.Activate(at);
        var term = TenantSubscription.CreateInitial(tenant.TenantId, version.PlanVersionId, BillingPeriod.MONTHLY, at);
        term.ConfirmVerifiedPayment(Guid.NewGuid(), at); term.Activate(at, BillingPeriod.MONTHLY);
        db.AddRange(feature, plan, version, tenant, term);
        await db.SaveChangesAsync();
        return (tenant, term, feature);
    }

    [PostgreSqlFact]
    public async Task SuperAdminSyncNow_PushesCurrentSnapshotForOneOrAllTenants()
    {

        var recorder = new AiAdministrationTests.RecordingEntitlementClient();
        await using var host = new PlatformTenantWebApplicationFactory(true);
        host.ConfigureIntegration = builder => builder.ConfigureServices(services =>
            Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<IAiEntitlementClient>(services, recorder));
        using var sa = host.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(host, sa, sa, false);

        var one = await sa.PostAsync($"/api/admin/platform/ai/entitlements/sync?tenantId={setup.TenantId}", null);
        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        Assert.Equal(1, JsonDocument.Parse(await one.Content.ReadAsStringAsync()).RootElement.GetProperty("sent").GetInt32());
        Assert.Equal(AiEntitlementSync.FeatureCodes.Count,recorder.Sent.Count);
        var snapshot = Assert.Single(recorder.Sent,s=>s.CapabilityCode==AiEntitlementSync.FeatureCode);
        Assert.Equal(setup.TenantId, snapshot.TenantId);
        Assert.Equal(AiEntitlementSync.FeatureCode, snapshot.CapabilityCode);

        var all = await sa.PostAsync("/api/admin/platform/ai/entitlements/sync", null);
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.True(JsonDocument.Parse(await all.Content.ReadAsStringAsync()).RootElement.GetProperty("sent").GetInt32() >= 1);
        Assert.Contains(recorder.Sent.Skip(AiEntitlementSync.FeatureCodes.Count), s => s.TenantId == setup.TenantId);
    }

    [PostgreSqlFact]
    public async Task Reconciliation_ExportsResolvedWindowAndDedicatedSignedContract_AfterCommit()
    {
        using var database = new PostgreSqlTestDatabase();
        await using var db = Open(database.ConnectionString);
        var at = DateTimeOffset.UtcNow;
        var clock = new AdjustableTimeProvider(at);
        var seed = await Seed(db, at, true);
        using var rsa = RSA.Create(2048);
        var keyPath = Path.Combine(Path.GetTempPath(), "platform-ai-test-" + Guid.NewGuid().ToString("N") + ".pem");
        await File.WriteAllTextAsync(keyPath, rsa.ExportPkcs8PrivateKeyPem());
        try
        {
            var handler = new InspectRequest(db, rsa, at);
            var config = Config(new() { ["ASPNETCORE_ENVIRONMENT"] = "Development", ["AiEntitlement:BaseUrl"] = "http://ai-service:8080/",
                ["AiEntitlement:AllowedAuthority"] = "ai-service:8080", ["AiEntitlement:AllowLocalHttp"] = "true",
                ["AiServiceAuthentication:Issuer"] = "https://issuer.test", ["AiServiceAuthentication:Audience"] = "ai.test",
                ["AiServiceAuthentication:KeyId"] = "platform-test", ["AiServiceAuthentication:PrivateKeyPath"] = keyPath });
            var source = new AiEntitlementSource(db, clock, config);
            var snapshot = await source.EvaluateAsync(seed.Tenant.TenantId, default);
            Assert.True(snapshot.IsEntitled); Assert.True(snapshot.SourceRevision > 0);
            Assert.Equal(at.AddSeconds(120), snapshot.EffectiveUntil);
            Assert.Equal(seed.Term.SubscriptionId, snapshot.SourceSubscriptionId);
            using var http = new HttpClient(handler);
            var client = new AiEntitlementClient(http, config, clock);
            await client.SendAsync(snapshot, default);
            await client.SendAsync(snapshot, default); // safe immutable transport replay
            var result = await new AiEntitlementSync(source, client).RunAsync(null, 1, 2, default);
            Assert.Equal(1, result.Sent); Assert.Null(result.NextTenant);
            Assert.Equal(2 + AiEntitlementSync.FeatureCodes.Count, handler.Calls);
            // Migrations create exactly the tables the EF model maps (no hand-maintained count).
            var modelTables = db.Model.GetEntityTypes().Select(t => t.GetTableName()).Where(n => n is not null).Distinct().Count();
            Assert.Equal(modelTables, await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema=current_schema() AND table_type='BASE TABLE' AND table_name <> '__EFMigrationsHistory'").SingleAsync());
            Assert.Equal(db.Database.GetMigrations().Count(), await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM \"__EFMigrationsHistory\"").SingleAsync());
        }
        finally { File.Delete(keyPath); }
    }

    [PostgreSqlFact]
    public async Task SerializedEvaluation_ObservesTimeAfterLock_WithoutDomainVersionMutation()
    {
        using var database = new PostgreSqlTestDatabase();
        var now = DateTimeOffset.UtcNow;
        var at = new DateTimeOffset(now.Ticks - now.Ticks % 10, TimeSpan.Zero); // PostgreSQL microsecond precision
        await using var seedDb = Open(database.ConnectionString);
        var seed = await Seed(seedDb, at, true);
        var boundary = seed.Term.EndsAt;
        await seedDb.SaveChangesAsync();
        var tenantVersion = seed.Tenant.Version; var termVersion = seed.Term.Version;
        var clock = new AdjustableTimeProvider(at);
        await using var firstDb = Open(database.ConnectionString);
        var first = await new AiEntitlementSource(firstDb, clock, Config()).EvaluateAsync(seed.Tenant.TenantId, default);
        Assert.True(first.IsEntitled); Assert.Equal(at.AddSeconds(120), first.EffectiveUntil);
        await using var blocker = new NpgsqlConnection(database.ConnectionString);
        await blocker.OpenAsync(); await using var tx = await blocker.BeginTransactionAsync();
        await using (var cmd = new NpgsqlCommand("SELECT pg_advisory_xact_lock(@key)", blocker, tx))
        { cmd.Parameters.AddWithValue("key", AiEntitlementSource.LockKey(seed.Tenant.TenantId)); await cmd.ExecuteNonQueryAsync(); }
        await using var waitingDb = Open(database.ConnectionString);
        var waiting = Task.Run(() => new AiEntitlementSource(waitingDb, clock, Config()).EvaluateAsync(seed.Tenant.TenantId, default));
        // Prove this evaluation is waiting in PostgreSQL, not just Task scheduling.
        for (var i = 0; i < 100; i++)
        {
            await using var cmd = new NpgsqlCommand("SELECT count(*) FROM pg_locks WHERE locktype='advisory' AND NOT granted AND database=(SELECT oid FROM pg_database WHERE datname=current_database())", blocker, tx);
            if (Convert.ToInt64(await cmd.ExecuteScalarAsync()) > 0) break;
            if (i == 99) throw new InvalidOperationException("Reconciliation did not reach its lock");
            await Task.Delay(10);
        }
        Assert.False(waiting.IsCompleted);
        clock.SetUtcNow(boundary); await tx.CommitAsync();
        var second = await waiting;
        Assert.False(second.IsEntitled); Assert.True(second.SourceRevision > first.SourceRevision);
        Assert.Equal(boundary, second.SourceEvaluatedAt);
        var snapshots = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var concurrent = Open(database.ConnectionString);
            return await new AiEntitlementSource(concurrent, clock, Config()).EvaluateAsync(seed.Tenant.TenantId, default);
        }));
        Assert.All(snapshots, s => { Assert.False(s.IsEntitled); Assert.True(s.SourceRevision > second.SourceRevision); });
        Assert.Equal(4, snapshots.Select(s => s.SourceRevision).Distinct().Count());
        clock.SetUtcNow(seed.Term.EndsAt);
        await using var expiredDb = Open(database.ConnectionString);
        var expired = await new AiEntitlementSource(expiredDb, clock, Config()).EvaluateAsync(seed.Tenant.TenantId, default);
        Assert.False(expired.IsEntitled); Assert.Null(expired.SourceSubscriptionId);
        Assert.Equal(tenantVersion, (await expiredDb.Tenants.SingleAsync()).Version);
        Assert.Equal(termVersion, (await expiredDb.TenantSubscriptions.SingleAsync()).Version);
    }

    private sealed class InspectRequest(PlatformTenantDbContext db, RSA rsa, DateTimeOffset at) : HttpMessageHandler
    {
        internal int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Null(db.Database.CurrentTransaction);
            Assert.Equal("http://ai-service:8080/internal/ai/entitlements", request.RequestUri!.AbsoluteUri);
            Assert.Equal(HttpMethod.Put, request.Method);
            var token = new JwtSecurityTokenHandler();
            var principal = token.ValidateToken(request.Headers.Authorization!.Parameter!, new TokenValidationParameters
            {
                IssuerSigningKey = new RsaSecurityKey(rsa), ValidIssuer = "https://issuer.test", ValidAudience = "ai.test",
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidateLifetime = false
            }, out var verified);
            var jwt = Assert.IsType<JwtSecurityToken>(verified);
            Assert.Equal("platform-test", jwt.Header.Kid); Assert.Equal("JWT", jwt.Header.Typ);
            Assert.Equal(AiEntitlementClient.Subject, jwt.Subject);
            Assert.Equal(AiEntitlementClient.Subject, principal.FindFirst("service")!.Value);
            Assert.Equal(120, Convert.ToInt64(jwt.Payload["exp"]) - Convert.ToInt64(jwt.Payload["iat"]));
            Assert.Equal(Convert.ToInt64(jwt.Payload["iat"]), Convert.ToInt64(jwt.Payload["nbf"]));
            Assert.True(Guid.TryParse(jwt.Id, out _));
            Assert.True(Guid.TryParse(request.Headers.GetValues("X-Correlation-Id").Single(), out _));
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var capability=body.RootElement.GetProperty("capability_code").GetString();
            Assert.Contains(capability,AiEntitlementSync.FeatureCodes);
            Assert.Equal(capability==AiEntitlementSync.FeatureCode,body.RootElement.GetProperty("is_entitled").GetBoolean());
            Assert.Equal(at, body.RootElement.GetProperty("source_evaluated_at").GetDateTimeOffset());
            // Nine entitlement fields plus the package-owned model list and token policy.
            Assert.Equal(11, body.RootElement.EnumerateObject().Count());
            Assert.True(body.RootElement.TryGetProperty("ai_models", out _));
            Assert.True(body.RootElement.TryGetProperty("ai_usage_limits", out _));
            Calls++;
            return new(HttpStatusCode.OK);
        }
    }
}
