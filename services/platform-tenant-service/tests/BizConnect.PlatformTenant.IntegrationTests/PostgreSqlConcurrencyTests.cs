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
