using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Trait("Category", "PostgreSql")]
[Collection("PostgreSql verification")]
public sealed class PostgreSqlConcurrencyTests
{
    private static readonly DateTimeOffset Now = new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();

    [PostgreSqlFact]
    public async Task PlanVersion_ConcurrentSuccessors_ExecuteForUpdate_AndOnlyOneWins()
    {
        using var provider = new PostgreSqlTestScope();
        var gate = new LockGate();
        await using var factory = new PlatformTenantWebApplicationFactory(true, gate);
        var seed = await Seed(factory);
        gate.Arm("platform_plans");
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => admin.PostAsJsonAsync($"/api/admin/platform/plans/{seed.PlanId}/versions", new CreatePlanVersionRequest
        {
            VersionNo = 2,
            PriceAmount = 100m,
            Currency = "VND",
            BillingPeriod = BillingPeriod.MONTHLY,
            EffectiveFrom = Now.AddDays(1),
            Features = [],
            Quotas = []
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } })));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        foreach (var response in results) response.Dispose();
        gate.AssertExecuted();
        await using var scope = factory.Services.CreateAsyncScope();
        var versions = await scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>().PlanVersions.AsNoTracking().OrderBy(v => v.VersionNo).ToArrayAsync();
        Assert.Equal(2, versions.Length);
        Assert.Equal(Now.AddDays(1), versions[0].EffectiveTo);
        Assert.Equal(versions[0].EffectiveTo, versions[1].EffectiveFrom);
        Assert.Null(versions[1].EffectiveTo);
    }

    [PostgreSqlFact]
    [Trait("Category", "Critical")]
    public async Task Approval_ConcurrentRequests_ProduceExactlyOneAggregateAndBothOutboxEvents()
    {
        using var provider = new PostgreSqlTestScope();
        var gate = new LockGate();
        await using var factory = new PlatformTenantWebApplicationFactory(true, gate);
        var seed = await Seed(factory);
        gate.Arm("association_registrations");
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => admin.PostAsync($"/api/admin/association-registrations/{seed.RegistrationId}/approve", null)));
        var tenantIds = new List<Guid>();
        foreach (var response in results)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            tenantIds.Add(body.RootElement.GetProperty("tenant").GetProperty("tenantId").GetGuid());
            response.Dispose();
        }
        Assert.Equal(tenantIds[0], tenantIds[1]);
        gate.AssertExecuted();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Single(await db.Tenants.ToArrayAsync());
        Assert.Single(await db.TenantProfiles.ToArrayAsync());
        Assert.Single(await db.TenantSubscriptions.ToArrayAsync());
        Assert.Single(await db.TenantStatusHistory.ToArrayAsync());
        var registration = await db.AssociationRegistrations.Include(r => r.History).SingleAsync();
        Assert.Equal(AssociationRegistrationStatus.APPROVED, registration.Status);
        Assert.Equal(tenantIds[0], registration.ApprovedTenantId);
        Assert.Single(registration.History, h => h.ToStatus == AssociationRegistrationStatus.APPROVED);
        Assert.Equal(1, await db.OutboxMessages.CountAsync(m => m.EventType == SubscriptionInvoiceRequest.EventType));
        Assert.Equal(1, await db.OutboxMessages.CountAsync(m => m.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested));
    }

    [PostgreSqlFact]
    public async Task PaymentAndInbox_ConcurrentSameEventSameInvoiceAndDifferentInvoice()
    {
        foreach (var scenario in new[] { "same-event", "same-invoice", "different-invoice" })
        {
            using var provider = new PostgreSqlTestScope();
            var gate = new LockGate();
            await using var factory = new PlatformTenantWebApplicationFactory(true, gate);
            var seed = await Seed(factory);
            var approved = await Approve(factory, seed.RegistrationId);
            var first = Payment(approved);
            var second = scenario == "same-event" ? first : first with { EventId = Guid.NewGuid(), InvoiceId = scenario == "same-invoice" ? first.InvoiceId : Guid.NewGuid() };
            gate.Arm("tenants");
            var results = await Task.WhenAll(new[] { first, second }.Select(payment =>
                Attempt<IPlatformSubscriptionPaymentHandler, VerifiedPaymentResult>(factory, handler => handler.HandleAsync(payment, default))));
            gate.AssertExecuted();
            if (scenario == "different-invoice")
            {
                Assert.Single(results, r => r.Error is null);
                Assert.IsType<ConflictException>(Assert.Single(results, r => r.Error is not null).Error);
            }
            else Assert.All(results, r => Assert.Null(r.Error));
            if (scenario == "same-event") Assert.Single(results, r => r.Value!.WasDuplicateEvent);
            var winner = results[0].Error is null ? first : second;
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            Assert.Equal(scenario == "same-event" ? 1 : 2, await db.InboxMessages.CountAsync());
            Assert.Equal(scenario == "same-invoice" ? 2 : 1, await db.InboxMessages.CountAsync(m => m.Status == InboxMessageStatus.PROCESSED));
            Assert.Equal(winner.InvoiceId, (await db.TenantSubscriptions.SingleAsync()).BillingInvoiceId);
            Assert.Equal(TenantStatus.PROVISIONING, (await db.Tenants.SingleAsync()).Status);
            Assert.Equal(2, await db.TenantStatusHistory.CountAsync());
            Assert.Equal(1, await db.TenantStatusHistory.CountAsync(h => h.ToStatus == TenantStatus.PROVISIONING));
            Assert.Equal(1, await db.OutboxMessages.CountAsync(m => m.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested));
            Assert.Equal(2, await db.OutboxMessages.CountAsync());
            // An identical EventId with changed semantic payload is not an idempotent retry.
            await Assert.ThrowsAsync<ConflictException>(() => Run<IPlatformSubscriptionPaymentHandler, VerifiedPaymentResult>(factory,
                handler => handler.HandleAsync(winner with { InvoiceId = Guid.NewGuid() }, default)));
            db.ChangeTracker.Clear();
            Assert.Equal(winner.InvoiceId, (await db.TenantSubscriptions.SingleAsync()).BillingInvoiceId);
            Assert.Equal(2, await db.TenantStatusHistory.CountAsync());
        }
    }

    [PostgreSqlFact]
    public async Task PendingRenewAndChangePlan_AreSerialized_AndPhysicalIndexRejectsBypass()
    {
        using var provider = new PostgreSqlTestScope();
        var gate = new LockGate();
        await using var factory = new PlatformTenantWebApplicationFactory(true, gate);
        var seed = await Seed(factory);
        var approved = await Activate(factory, seed.RegistrationId);
        var target = Version(seed.PlanId, 2, Now.AddHours(-1));
        await Run<IPlatformCatalogRepository, bool>(factory, async repository => { await repository.AddPlanVersionAtomicAsync(target, default); return true; });
        gate.Arm("tenants");
        using var tenantClient = factory.CreateAuthenticatedClient(tenantId: approved.Tenant.TenantId, role: "ASSOCIATION_ADMIN");
        var results = await Task.WhenAll(new[] { "renew", "change-plan" }.Select(route =>
            tenantClient.PostAsJsonAsync($"/api/tenants/{approved.Tenant.TenantId}/subscriptions/{route}", new RenewSubscriptionRequest(target.PlanVersionId))));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        foreach (var response in results) response.Dispose();
        gate.AssertExecuted();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(1, await db.TenantSubscriptions.CountAsync(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT));
        var active = await db.TenantSubscriptions.SingleAsync(s => s.Status == TenantSubscriptionStatus.ACTIVE);
        db.TenantSubscriptions.Add(TenantSubscription.CreateNext(active.TenantId, target.PlanVersionId, BillingPeriod.MONTHLY, active.EndsAt, Now, SubscriptionOperation.RENEW));
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [PostgreSqlFact]
    public async Task FeatureOverride_ConcurrentOverlappingIntervals_OnlyOneCommits() => await OverrideRace(false);

    [PostgreSqlFact]
    public async Task QuotaOverride_ConcurrentOverlappingIntervals_OnlyOneCommits() => await OverrideRace(true);

    private static async Task OverrideRace(bool quota)
    {
        using var provider = new PostgreSqlTestScope();
        var gate = new LockGate();
        await using var factory = new PlatformTenantWebApplicationFactory(true, gate);
        var seed = await Seed(factory);
        var approved = await Activate(factory, seed.RegistrationId);
        gate.Arm("tenants");
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Attempt<ITenantOperationsRepository, bool>(factory, async repository =>
        {
            if (quota) await repository.CreateQuotaOverrideAsync(approved.Tenant.TenantId, new(seed.QuotaId, 25m, "Race", Now, Now.AddDays(2)), Actor, Now, default);
            else await repository.CreateFeatureOverrideAsync(approved.Tenant.TenantId, new(seed.FeatureId, true, "Race", Now, Now.AddDays(2)), Actor, Now, default);
            return true;
        })));
        Assert.Single(results, r => r.Error is null);
        Assert.IsType<ConflictException>(Assert.Single(results, r => r.Error is not null).Error);
        gate.AssertExecuted();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(1, quota ? await db.TenantQuotaOverrides.CountAsync() : await db.TenantFeatureOverrides.CountAsync());
    }

    [PostgreSqlFact]
    public async Task LifecycleRace_PreservesCommittedHistoryAndVersion()
    {
        using var provider = new PostgreSqlTestScope();
        var gate = new LockGate();
        await using var factory = new PlatformTenantWebApplicationFactory(true, gate);
        var seed = await Seed(factory);
        var approved = await Activate(factory, seed.RegistrationId);
        gate.Arm("tenants");
        var results = await Task.WhenAll(
            Attempt<ITenantOperationsRepository, TenantLifecycleResponse>(factory, r => r.SuspendAsync(approved.Tenant.TenantId, "Suspend race", Actor, Now, default)),
            Attempt<ITenantOperationsRepository, TenantLifecycleResponse>(factory, r => r.StartClosingAsync(approved.Tenant.TenantId, "Close race", Actor, Now, default)));
        Assert.Null(results[1].Error); // Closing is valid from ACTIVE or SUSPENDED.
        if (results[0].Error is not null) Assert.IsType<ConflictException>(results[0].Error);
        gate.AssertExecuted();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var tenant = await db.Tenants.Include(t => t.StatusHistory).SingleAsync();
        Assert.Equal(TenantStatus.CLOSING, tenant.Status);
        Assert.Equal(3 + results.Count(r => r.Error is null), tenant.StatusHistory.Count);
        Assert.Equal((long)tenant.StatusHistory.Count, tenant.Version);
        var closing = Assert.Single(tenant.StatusHistory, h => h.ToStatus == TenantStatus.CLOSING);
        Assert.Equal(results[0].Error is null ? TenantStatus.SUSPENDED : TenantStatus.ACTIVE, closing.FromStatus);
    }

    [PostgreSqlFact]
    public async Task FeaturePreference_ConcurrentWritesAndPhysicalUniqueKey()
    {
        using var provider = new PostgreSqlTestScope();
        var gate = new LockGate();
        await using var factory = new PlatformTenantWebApplicationFactory(true, gate);
        var seed = await Seed(factory);
        var approved = await Activate(factory, seed.RegistrationId);
        gate.Arm("tenants");
        await Task.WhenAll(new[] { false, true }.Select(enabled => Run<ITenantOperationsRepository, EffectiveFeatureResponse>(factory,
            r => r.SetFeaturePreferenceAsync(approved.Tenant.TenantId, "PG_FEATURE", enabled, Now, default))));
        gate.AssertExecuted();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var setting = Assert.Single(await db.TenantSettings.ToArrayAsync());
        Assert.Equal("feature.PG_FEATURE.enabled", setting.SettingKey);
        Assert.Equal(TenantSettingValueType.BOOLEAN, setting.ValueType);
        var effective = await scope.ServiceProvider.GetRequiredService<ITenantOperationsRepository>().GetEffectiveFeaturesAsync(approved.Tenant.TenantId, Now, default);
        var feature = Assert.Single(effective.Features);
        Assert.True(feature.PlatformEnabled);
        Assert.Equal(bool.Parse(setting.SettingValue), feature.TenantEnabled);
        Assert.Equal(feature.PlatformEnabled && feature.TenantEnabled, feature.OperationalEnabled);
        db.TenantSettings.Add(TenantSetting.Create(setting.TenantId, setting.SettingKey, "true", TenantSettingValueType.BOOLEAN, Now));
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [PostgreSqlFact]
    public async Task TenantCode_PhysicalUniqueIndexRejectsControlledCollision()
    {
        using var provider = new PostgreSqlTestScope();
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var seed = await Seed(factory);
        var approved = await Approve(factory, seed.RegistrationId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        db.Tenants.Add(Tenant.CreatePending(Guid.NewGuid(), approved.Tenant.TenantCode, "Collision", "UTC", "en", Actor, Now));
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        db.ChangeTracker.Clear();
        Assert.Single(await db.Tenants.ToArrayAsync());
    }

    private static PlanVersion Version(Guid planId, int number, DateTimeOffset start) => PlanVersion.Create(planId, number, 100m, "VND", BillingPeriod.MONTHLY, start, null, Now, [], []);
    private sealed record SeedIds(Guid PlanId, Guid RegistrationId, Guid FeatureId, Guid QuotaId);

    private static async Task<SeedIds> Seed(PlatformTenantWebApplicationFactory factory)
    {
        factory.Clock.SetUtcNow(Now);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.True(db.Database.IsNpgsql());
        var plan = PlatformPlan.Create("PG_" + Guid.NewGuid().ToString("N"), "PostgreSQL test", null, CatalogStatus.ACTIVE, Now);
        var feature = FeatureDefinition.Create("PG_FEATURE", "Feature", null, CatalogStatus.ACTIVE);
        var quota = QuotaDefinition.Create("PG_QUOTA", "Quota", "items", null);
        var version = PlanVersion.Create(plan.PlanId, 1, 100m, "VND", BillingPeriod.MONTHLY, Now.AddDays(-1), null, Now, [(feature.FeatureId, true)], [(quota.QuotaId, 100m)]);
        var registration = AssociationRegistration.CreateDraft(Actor, "PG Association", "PG", "pg@example.test", null, null, "Representative", "rep@example.test", version.PlanVersionId, Now);
        registration.Submit(Actor, Now);
        registration.StartReview(Actor, Now);
        db.AddRange(plan, feature, quota, version, registration);
        await db.SaveChangesAsync();
        return new(plan.PlanId, registration.AssociationRegistrationId, feature.FeatureId, quota.QuotaId);
    }

    private static Task<TenantApprovalPersistenceResult> Approve(PlatformTenantWebApplicationFactory factory, Guid registrationId) =>
        Run<ITenantRepository, TenantApprovalPersistenceResult>(factory, r => r.ApproveRegistrationAsync(registrationId, Actor, Now, new("UTC", "en"), default));

    private static async Task<TenantApprovalPersistenceResult> Activate(PlatformTenantWebApplicationFactory factory, Guid registrationId)
    {
        var approved = await Approve(factory, registrationId);
        await Run<IPlatformSubscriptionPaymentHandler, VerifiedPaymentResult>(factory, r => r.HandleAsync(Payment(approved), default));
        await Run<IOutboxDispatcher, OutboxDispatchResult>(factory, r => r.DispatchDueAsync(default));
        await Run<ITenantActivationRepository, TenantActivationPersistenceResult>(factory, r => r.CompleteProvisioningAsync(approved.Tenant.TenantId, Now, default));
        return approved;
    }

    private static PlatformSubscriptionPaymentVerified Payment(TenantApprovalPersistenceResult approved) => new(Guid.NewGuid(), Guid.NewGuid(), approved.Tenant.TenantId, approved.Subscription.SubscriptionId, Now, Now, null);
    private static async Task<T> Run<TService, T>(PlatformTenantWebApplicationFactory factory, Func<TService, Task<T>> action) where TService : notnull
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }
    private sealed record Outcome<T>(T? Value, ConflictException? Error);
    private static async Task<Outcome<T>> Attempt<TService, T>(PlatformTenantWebApplicationFactory factory, Func<TService, Task<T>> action) where TService : notnull
    {
        try { return new(await Run(factory, action), null); }
        catch (ConflictException error) { return new(default, error); }
    }

    // Barrier before SQL execution ensures both independent connections reach the contested lock.
    // ReaderExecuted records actual completed PostgreSQL commands, never connection/parameter values.
    private sealed class LockGate : DbCommandInterceptor
    {
        private string? _table;
        private int _arrivals;
        private TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ConcurrentBag<string> _executed = [];
        public void Arm(string table) { _table = table; _arrivals = 0; _ready = new(TaskCreationOptions.RunContinuationsAsynchronously); }
        private bool Matches(DbCommand command) => _table is not null && command.CommandText.Contains("FROM " + _table, StringComparison.OrdinalIgnoreCase) && command.CommandText.Contains("FOR UPDATE", StringComparison.OrdinalIgnoreCase);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (Matches(command) && Interlocked.Increment(ref _arrivals) <= 2)
            {
                if (Volatile.Read(ref _arrivals) == 2) _ready.TrySetResult();
                await _ready.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Matches(command)) _executed.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
        public void AssertExecuted() => Assert.True(_executed.Count >= 2, "Both PostgreSQL FOR UPDATE commands must actually execute.");
    }
}
