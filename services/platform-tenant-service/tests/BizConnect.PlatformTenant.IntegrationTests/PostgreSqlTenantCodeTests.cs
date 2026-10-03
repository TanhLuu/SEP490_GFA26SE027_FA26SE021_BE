using System.Collections.Concurrent;
using System.Net;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Integration;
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
public sealed class PostgreSqlTenantCodeTests
{
    private static readonly DateTimeOffset Now = new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();

    [PostgreSqlFact]
    public async Task ConcurrentCollision_RetriesOnlyLoser_BothApprovalsCommitExactlyOnce()
    {
        using var provider = new PostgreSqlTestScope();
        var generator = new ScriptedGenerator(attempt => attempt <= 2 ? "COLLISION" : "UNIQUE-" + attempt);
        var gate = new ApprovalWrites { SynchronizeFirstTwo = true };
        await using var factory = new PlatformTenantWebApplicationFactory(true, gate, generator);
        var ids = await Seed(factory, 2);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var responses = await Task.WhenAll(ids.Select(id => admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null)))
            .WaitAsync(TimeSpan.FromSeconds(30));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        foreach (var response in responses) response.Dispose();
        Assert.Equal(3, generator.Calls);
        Assert.Equal(3, gate.ContextIds.Distinct().Count());
        Assert.Equal(3, gate.TransactionIds.Distinct().Count());
        var collision = Assert.Single(gate.Failures);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, collision.SqlState);
        Assert.Equal("ux_tenants_tenant_code", collision.ConstraintName);
        await AssertState(factory, approved: 2, pending: 0);
        // Approval replay is still idempotent and must not regenerate identities or side effects.
        foreach (var id in ids)
        {
            using var replay = await admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null);
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        }
        Assert.Equal(3, generator.Calls);
        await AssertState(factory, approved: 2, pending: 0);
    }

    [PostgreSqlFact]
    public async Task ExistingCode_PrecheckRegenerates_AndApprovesOnce()
    {
        using var provider = new PostgreSqlTestScope();
        var generator = new ScriptedGenerator(attempt => attempt == 1 ? "EXISTING" : "NEW-CODE");
        await using var factory = new PlatformTenantWebApplicationFactory(true, tenantIdentityGenerator: generator);
        var id = Assert.Single(await Seed(factory, 1));
        await AddExisting(factory, "EXISTING");
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var response = await admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, generator.Calls);
        await AssertState(factory, approved: 1, pending: 0, competingTenants: 1);
    }

    [PostgreSqlFact]
    public async Task CollisionAfterPrecheck_23505RetriesInFreshTransaction_ThenSucceeds()
    {
        using var provider = new PostgreSqlTestScope();
        var generator = new ScriptedGenerator(attempt => "RACE-" + attempt);
        var writes = new ApprovalWrites { InsertCompetitor = attempt => attempt == 1 };
        await using var factory = new PlatformTenantWebApplicationFactory(true, writes, generator);
        var id = Assert.Single(await Seed(factory, 1));
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var response = await admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, generator.Calls);
        Assert.Equal("ux_tenants_tenant_code", Assert.Single(writes.Failures).ConstraintName);
        Assert.Equal(2, writes.ContextIds.Distinct().Count());
        Assert.Equal(2, writes.TransactionIds.Distinct().Count());
        await AssertState(factory, approved: 1, pending: 0, competingTenants: 1);
    }

    [PostgreSqlFact]
    public async Task ExistingCollisionEveryTime_StopsAtFive_WithoutApprovalWrites()
    {
        using var provider = new PostgreSqlTestScope();
        var generator = new ScriptedGenerator(_ => "EXISTING");
        var writes = new ApprovalWrites();
        await using var factory = new PlatformTenantWebApplicationFactory(true, writes, generator);
        var id = Assert.Single(await Seed(factory, 1));
        await AddExisting(factory, "EXISTING");
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var response = await admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("after 5 attempts", await response.Content.ReadAsStringAsync());
        Assert.Equal(5, generator.Calls);
        Assert.Empty(writes.ContextIds);
        Assert.Empty(writes.Failures);
        await AssertState(factory, approved: 0, pending: 1, competingTenants: 1);
    }

    [PostgreSqlFact]
    public async Task DatabaseCollisionEveryTime_StopsAtFive_RollsBackEntireApproval()
    {
        using var provider = new PostgreSqlTestScope();
        var generator = new ScriptedGenerator(attempt => "RACE-" + attempt);
        var writes = new ApprovalWrites { InsertCompetitor = _ => true };
        await using var factory = new PlatformTenantWebApplicationFactory(true, writes, generator);
        var id = Assert.Single(await Seed(factory, 1));
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var response = await admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("after 5 attempts", await response.Content.ReadAsStringAsync());
        Assert.Equal(5, generator.Calls);
        Assert.Equal(5, writes.Failures.Count);
        Assert.All(writes.Failures, error =>
        {
            Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
            Assert.Equal("ux_tenants_tenant_code", error.ConstraintName);
        });
        Assert.Equal(5, writes.ContextIds.Distinct().Count());
        Assert.Equal(5, writes.TransactionIds.Distinct().Count());
        await AssertState(factory, approved: 0, pending: 1, competingTenants: 5);
    }

    [PostgreSqlFact]
    public async Task MixedPrecheckAndInsertCollisions_ShareOneFiveAttemptBudget()
    {
        using var provider = new PostgreSqlTestScope();
        var generator = new ScriptedGenerator(attempt => attempt == 1 ? "EXISTING" : "RACE-" + attempt);
        var writes = new ApprovalWrites { InsertCompetitor = _ => true };
        await using var factory = new PlatformTenantWebApplicationFactory(true, writes, generator);
        var id = Assert.Single(await Seed(factory, 1));
        await AddExisting(factory, "EXISTING");
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var response = await admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(5, generator.Calls);
        Assert.Equal(4, writes.Failures.Count);
        await AssertState(factory, approved: 0, pending: 1, competingTenants: 5);
    }

    [PostgreSqlFact]
    public async Task OtherUniqueViolation_DoesNotRetryTenantCode_AndRollsBack()
    {
        using var provider = new PostgreSqlTestScope();
        var generator = new ScriptedGenerator(attempt => "UNIQUE-" + attempt);
        var writes = new ApprovalWrites { DuplicateSubscription = true };
        await using var factory = new PlatformTenantWebApplicationFactory(true, writes, generator);
        var id = Assert.Single(await Seed(factory, 1));
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var response = await admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(1, generator.Calls);
        var error = Assert.Single(writes.Failures);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("ux_tenant_subscriptions_pending", error.ConstraintName);
        await AssertState(factory, approved: 0, pending: 1);
    }

    [PostgreSqlFact]
    public async Task TenantPrimaryKeyViolation_IsNotATenantCodeCollision_AndDoesNotRetry()
    {
        using var provider = new PostgreSqlTestScope();
        var existingId = Guid.NewGuid();
        var generator = new ScriptedGenerator(attempt => "NEW-" + attempt, _ => existingId);
        var writes = new ApprovalWrites();
        await using var factory = new PlatformTenantWebApplicationFactory(true, writes, generator);
        var id = Assert.Single(await Seed(factory, 1));
        await AddExisting(factory, "EXISTING", existingId);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var response = await admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(1, generator.Calls);
        var error = Assert.Single(writes.Failures);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("tenants", error.TableName);
        Assert.Equal("PK_tenants", error.ConstraintName);
        await AssertState(factory, approved: 0, pending: 1, competingTenants: 1);
    }

    [PostgreSqlFact]
    public async Task ForeignKeyViolation_DoesNotRetryTenantCode_AndRollsBack()
    {
        using var provider = new PostgreSqlTestScope();
        var generator = new ScriptedGenerator(attempt => "UNIQUE-" + attempt);
        var writes = new ApprovalWrites { InvalidProfileForeignKey = true };
        await using var factory = new PlatformTenantWebApplicationFactory(true, writes, generator);
        var id = Assert.Single(await Seed(factory, 1));
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var response = await admin.PostAsync($"/api/admin/association-registrations/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(1, generator.Calls);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.Single(writes.Failures).SqlState);
        await AssertState(factory, approved: 0, pending: 1);
    }

    private static async Task<Guid[]> Seed(PlatformTenantWebApplicationFactory factory, int count)
    {
        factory.Clock.SetUtcNow(Now);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.True(db.Database.IsNpgsql());
        var plan = PlatformPlan.Create("COLLISION_PLAN", "Collision test", null, CatalogStatus.ACTIVE, Now);
        var version = PlanVersion.Create(plan.PlanId, 1, 100m, "VND", BillingPeriod.MONTHLY, Now.AddDays(-1), null, Now, [], []);
        var registrations = Enumerable.Range(0, count).Select(_ =>
        {
            var registration = AssociationRegistration.CreateDraft(Actor, "Collision Association", "Collision", "test@example.test",
                null, null, "Representative", "rep@example.test", version.PlanVersionId, Now);
            registration.Submit(Actor, Now);
            registration.StartReview(Actor, Now);
            return registration;
        }).ToArray();
        db.AddRange(plan, version);
        db.AddRange(registrations);
        await db.SaveChangesAsync();
        return registrations.Select(r => r.AssociationRegistrationId).ToArray();
    }

    private static async Task AddExisting(PlatformTenantWebApplicationFactory factory, string code, Guid? tenantId = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        db.Tenants.Add(Tenant.CreatePending(tenantId ?? Guid.NewGuid(), code, "Competing tenant", "UTC", "en", Actor, Now));
        await db.SaveChangesAsync();
    }

    private static async Task AssertState(PlatformTenantWebApplicationFactory factory, int approved, int pending, int competingTenants = 0)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(approved + competingTenants, await db.Tenants.CountAsync());
        Assert.Equal(approved + competingTenants, await db.Tenants.Select(t => t.TenantCode).Distinct().CountAsync());
        Assert.Equal(approved, await db.TenantProfiles.CountAsync());
        Assert.Equal(approved, await db.TenantSubscriptions.CountAsync());
        Assert.Equal(approved + competingTenants, await db.TenantStatusHistory.CountAsync());
        Assert.Equal(approved * 2, await db.OutboxMessages.CountAsync());
        Assert.Equal(approved, await db.OutboxMessages.CountAsync(m => m.EventType == SubscriptionInvoiceRequest.EventType));
        Assert.Equal(approved, await db.OutboxMessages.CountAsync(m => m.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested));
        var registrations = await db.AssociationRegistrations.Include(r => r.History).AsNoTracking().ToArrayAsync();
        Assert.Equal(approved, registrations.Count(r => r.Status == AssociationRegistrationStatus.APPROVED));
        Assert.Equal(pending, registrations.Count(r => r.Status == AssociationRegistrationStatus.UNDER_REVIEW));
        foreach (var registration in registrations)
        {
            if (registration.Status == AssociationRegistrationStatus.APPROVED)
            {
                Assert.NotNull(registration.ApprovedTenantId);
                Assert.Single(registration.History, h => h.ToStatus == AssociationRegistrationStatus.APPROVED);
                Assert.Equal(1, await db.TenantProfiles.CountAsync(p => p.TenantId == registration.ApprovedTenantId));
                Assert.Equal(1, await db.TenantSubscriptions.CountAsync(s => s.TenantId == registration.ApprovedTenantId));
            }
            else
            {
                Assert.Null(registration.ApprovedTenantId);
                Assert.Equal(Now, registration.ReviewedAt);
                Assert.Equal(3, registration.Version);
                Assert.DoesNotContain(registration.History, h => h.ToStatus == AssociationRegistrationStatus.APPROVED);
            }
        }
    }

    private sealed class ScriptedGenerator(Func<int, string> code, Func<int, Guid>? identity = null) : ITenantIdentityGenerator
    {
        private int _calls;
        public int Calls => _calls;
        public (Guid TenantId, string TenantCode) Generate(string? preferredName, string legalName)
        {
            var attempt = Interlocked.Increment(ref _calls);
            return (identity?.Invoke(attempt) ?? Guid.NewGuid(), code(attempt));
        }
    }

    private sealed class ApprovalWrites : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _attempts;
        public bool SynchronizeFirstTwo { get; init; }
        public Func<int, bool>? InsertCompetitor { get; init; }
        public bool DuplicateSubscription { get; init; }
        public bool InvalidProfileForeignKey { get; init; }
        public ConcurrentQueue<Guid> ContextIds { get; } = new();
        public ConcurrentQueue<Guid> TransactionIds { get; } = new();
        public ConcurrentQueue<PostgresException> Failures { get; } = new();
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var db = eventData.Context!;
            if (!db.ChangeTracker.Entries<AssociationRegistration>().Any(e => e.Entity.Status == AssociationRegistrationStatus.APPROVED)) return result;
            var attempt = Interlocked.Increment(ref _attempts);
            ContextIds.Enqueue(db.ContextId.InstanceId);
            TransactionIds.Enqueue(db.Database.CurrentTransaction!.TransactionId);
            if (SynchronizeFirstTwo && attempt <= 2)
            {
                if (attempt == 2) _ready.TrySetResult();
                await _ready.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }
            var tenant = Assert.Single(db.ChangeTracker.Entries<Tenant>(), e => e.State == EntityState.Added).Entity;
            if (InsertCompetitor?.Invoke(attempt) == true)
            {
                // Real committed competitor AFTER the application's pre-check, on a different connection.
                await using var competitor = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>()
                    .UseNpgsql(db.Database.GetConnectionString()).Options);
                competitor.Tenants.Add(Tenant.CreatePending(Guid.NewGuid(), tenant.TenantCode, "Competing tenant", "UTC", "en", Actor, Now));
                await competitor.SaveChangesAsync(cancellationToken);
            }
            if (DuplicateSubscription)
            {
                var subscription = db.ChangeTracker.Entries<TenantSubscription>().Single().Entity;
                db.Add(TenantSubscription.CreateInitial(tenant.TenantId, subscription.PlanVersionId, BillingPeriod.MONTHLY, Now));
            }
            if (InvalidProfileForeignKey)
                db.Add(TenantProfile.CreateInitial(Guid.NewGuid(), "Orphan test", null, "test@example.test", null, null, Now));
            return result;
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            if (eventData.Exception.InnerException is PostgresException error) Failures.Enqueue(error);
            return Task.CompletedTask;
        }
    }
}
