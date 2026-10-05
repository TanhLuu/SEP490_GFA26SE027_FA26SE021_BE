using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using AssociationAdminAccessResponse = BizConnect.Contracts.Iam.V1.AssociationAdminAccessResponse;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Trait("Category", "PostgreSql")]
[Collection("PostgreSql verification")]
public sealed class PostgreSqlOutboxClaimTests
{
    private static readonly DateTimeOffset Now = new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);

    [PostgreSqlFact]
    public async Task AdditiveMigration_PreservesExistingRowsAndRetrySchedule_WithNullClaims()
    {
        // Only the fixture's newly created schema is migrated; never downgrade public.
        using var database = new PostgreSqlTestDatabase("20261001125133_AddSubscriptionLifecycle");
        await using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>()
            .UseNpgsql(database.ConnectionString, options => options.MigrationsHistoryTable("__EFMigrationsHistory",
                new Npgsql.NpgsqlConnectionStringBuilder(database.ConnectionString).SearchPath)).Options);
        var message = Message();
        var next = Now.AddSeconds(5);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO outbox_messages
                (event_id,event_type,aggregate_type,aggregate_id,payload_version,payload,occurred_at,status,retry_count,last_error,next_attempt_at)
            VALUES ({message.EventId},{message.EventType},{message.AggregateType},{message.AggregateId},
                {message.PayloadVersion},CAST({message.Payload} AS jsonb),{message.OccurredAt},'FAILED',1,'TRANSIENT',{next})
            """);
        Assert.Single(await db.Database.GetPendingMigrationsAsync());
        await db.GetService<IMigrator>().MigrateAsync();
        var retained = await db.OutboxMessages.AsNoTracking().SingleAsync();
        Assert.Equal(message.EventId, retained.EventId);
        Assert.Equal(message.EventType, retained.EventType);
        Assert.Equal(message.AggregateId, retained.AggregateId);
        Assert.Equal(message.AggregateType, retained.AggregateType);
        Assert.Equal(message.OccurredAt, retained.OccurredAt);
        Assert.Equal(message.PayloadVersion, retained.PayloadVersion);
        var payloadOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Assert.Equal(JsonSerializer.Deserialize<AssociationAdminAccessCommand>(message.Payload, payloadOptions),
            JsonSerializer.Deserialize<AssociationAdminAccessCommand>(retained.Payload, payloadOptions));
        Assert.Equal(OutboxMessageStatus.FAILED, retained.Status);
        Assert.Equal(1, retained.RetryCount);
        Assert.Equal("TRANSIENT", retained.LastError);
        Assert.Equal(next, retained.NextAttemptAt);
        Assert.Null(retained.ClaimToken);
        Assert.Null(retained.LeaseUntil);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [PostgreSqlFact]
    public Task SingleMessage_TwoSimultaneousClaimStatements_HaveOneOwner() => ConcurrentClaims(1, 1);

    [PostgreSqlFact]
    public Task TenMessages_TwoSimultaneousBatchesOfFive_AreDisjoint() => ConcurrentClaims(10, 5);

    private static async Task ConcurrentClaims(int count, int batchSize)
    {
        using var provider = new PostgreSqlTestScope();
        var barrier = new ClaimBarrier();
        await using var factory = new PlatformTenantWebApplicationFactory(true, barrier);
        var messages = Enumerable.Range(0, count).Select(index => Message(activate: index % 2 == 1)).ToArray();
        await Seed(factory, messages);
        var results = await Task.WhenAll(Claim(factory, Now, batchSize), Claim(factory, Now, batchSize))
            .WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(2, barrier.Arrivals);
        Assert.Empty(results[0].Select(m => m.EventId).Intersect(results[1].Select(m => m.EventId)));
        var claimed = results.SelectMany(m => m).ToArray();
        Assert.Equal(count, claimed.Length);
        Assert.Equal(count, claimed.Select(m => m.ClaimToken).Distinct().Count());
        Assert.All(results, batch => Assert.InRange(batch.Count, 0, batchSize));
        foreach (var row in claimed)
        {
            var persisted = await Read(factory, row.EventId);
            Assert.NotNull(row.ClaimToken);
            Assert.Equal(row.ClaimToken, persisted.ClaimToken);
            Assert.Equal(Now.Add(Lease), persisted.LeaseUntil);
        }
    }

    [PostgreSqlFact]
    public async Task SkipLocked_DoesNotWaitForRowHeldByAnotherTransaction()
    {
        using var provider = new PostgreSqlTestScope();
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var locked = Message();
        var available = Message();
        await Seed(factory, locked, available);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT * FROM outbox_messages WHERE event_id = {locked.EventId} FOR UPDATE");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        Assert.Equal(available.EventId, Assert.Single(await Claim(factory, Now, 5, timeout.Token)).EventId);
        await transaction.RollbackAsync();
    }

    [PostgreSqlFact]
    public async Task EligibilityMatrix_ExcludesNotDueTerminalPublishedExhaustedAndActiveLease()
    {
        using var provider = new PostgreSqlTestScope();
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var a = Message();
        var b = Message(); b.MarkFailed("TRANSIENT", Now.AddSeconds(-5), TimeSpan.FromSeconds(5));
        var c = Message(); c.MarkFailed("TRANSIENT", Now, TimeSpan.FromSeconds(5));
        var d = Message(); d.MarkTerminalFailure("ROLE_ALREADY_ASSIGNED");
        var e = Message(); e.MarkPublished(Now);
        var f = Message();
        f.MarkFailed("TRANSIENT", Now.AddMinutes(-1), TimeSpan.Zero);
        f.MarkFailed("TRANSIENT", Now.AddMinutes(-1), TimeSpan.Zero);
        var g = Message(); g.Claim(Guid.NewGuid(), Now, Lease);
        var h = Message(); h.Claim(Guid.NewGuid(), Now.Subtract(Lease), Lease);
        var expiredToken = h.ClaimToken;
        var unsupported = OutboxMessage.Create(Guid.NewGuid(), "billing.v1.NotAnIamCommand", null, null, 1, "{}", Now);
        await Seed(factory, a, b, c, d, e, f, g, h, unsupported);
        await using var scope = factory.Services.CreateAsyncScope();
        var claimed = await scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>()
            .ClaimDueAsync(Now, 20, 2, Lease, default);
        Assert.Equal(new[] { a.EventId, b.EventId, h.EventId }.Order(), claimed.Select(m => m.EventId).Order());
        Assert.NotEqual(expiredToken, Assert.Single(claimed, m => m.EventId == h.EventId).ClaimToken);
        Assert.Equal(g.ClaimToken, (await Read(factory, g.EventId)).ClaimToken);
        Assert.Null((await Read(factory, unsupported.EventId)).ClaimToken);
    }

    [PostgreSqlFact]
    public async Task AbandonedLease_ReclaimsInFreshScope_AndFencesAllThreeStaleCompletionPaths()
    {
        using var provider = new PostgreSqlTestScope();
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var message = Message();
        await Seed(factory, message);
        var first = Assert.Single(await Claim(factory, Now));
        Assert.Empty(await Claim(factory, Now.AddSeconds(29)));
        var second = Assert.Single(await Claim(factory, Now.Add(Lease)));
        Assert.Equal(first.EventId, second.EventId);
        Assert.Equal(first.Payload, second.Payload);
        Assert.NotEqual(first.ClaimToken, second.ClaimToken);
        Assert.Equal(Now.Add(Lease).Add(Lease), second.LeaseUntil);
        await using var staleScope = factory.Services.CreateAsyncScope();
        var stale = staleScope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>();
        Assert.False(await stale.MarkPublishedAsync(first.EventId, first.ClaimToken!.Value, Now.Add(Lease), default));
        Assert.False(await stale.MarkFailedAsync(first.EventId, first.ClaimToken.Value, "STALE", Now.Add(Lease), TimeSpan.Zero, default));
        Assert.False(await stale.MarkTerminalFailureAsync(first.EventId, first.ClaimToken.Value, "STALE", default));
        var retained = await Read(factory, first.EventId);
        Assert.Equal(second.ClaimToken, retained.ClaimToken);
        Assert.Equal(OutboxMessageStatus.PENDING, retained.Status);
        Assert.Equal(0, retained.RetryCount);
        Assert.Null(retained.LastError);
        await using var ownerScope = factory.Services.CreateAsyncScope();
        Assert.True(await ownerScope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>()
            .MarkPublishedAsync(second.EventId, second.ClaimToken!.Value, Now.Add(Lease), default));
        Assert.False(await stale.MarkTerminalFailureAsync(first.EventId, first.ClaimToken.Value, "STALE", default));
        var published = await Read(factory, first.EventId);
        Assert.Equal(OutboxMessageStatus.PUBLISHED, published.Status);
        Assert.Null(published.ClaimToken);
        Assert.Null(published.LeaseUntil);
        Assert.Null(published.NextAttemptAt);
        Assert.Null(published.LastError);
    }

    [PostgreSqlFact]
    [Trait("Category", "Critical")]
    public async Task TwoActualDispatchers_OneRemoteCall_NoTransactionOrRowLockAcrossIam()
    {
        using var provider = new PostgreSqlTestScope();
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        factory.Clock.SetUtcNow(Now);
        var message = Message();
        await Seed(factory, message);
        var iam = new RecordingIam(block: true);
        await using var scopeA = factory.Services.CreateAsyncScope();
        await using var scopeB = factory.Services.CreateAsyncScope();
        var first = Dispatcher(factory, scopeA, iam).DispatchDueAsync(default);
        try
        {
            await iam.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Null(scopeA.ServiceProvider.GetRequiredService<PlatformTenantDbContext>().Database.CurrentTransaction);
            // A separate connection can NOWAIT-lock the claimed row while the network adapter is blocked.
            await using (var probeScope = factory.Services.CreateAsyncScope())
            {
                var probe = probeScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
                await using var tx = await probe.Database.BeginTransactionAsync();
                await probe.Database.ExecuteSqlInterpolatedAsync($"SELECT * FROM outbox_messages WHERE event_id = {message.EventId} FOR UPDATE NOWAIT");
                await tx.RollbackAsync();
            }
            var second = await Dispatcher(factory, scopeB, iam).DispatchDueAsync(default).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(0, second.Attempted);
            Assert.Equal(1, iam.ActiveCalls);
            Assert.Equal(message.EventId, Assert.Single(iam.Commands));
        }
        finally { iam.Release.TrySetResult(); }
        Assert.Equal(1, (await first.WaitAsync(TimeSpan.FromSeconds(10))).Published);
        Assert.Equal(1, iam.MaximumConcurrency);
        var persisted = await Read(factory, message.EventId);
        Assert.Equal(OutboxMessageStatus.PUBLISHED, persisted.Status);
        Assert.Null(persisted.ClaimToken);
        Assert.Null(persisted.LeaseUntil);
    }

    [PostgreSqlFact]
    public async Task RemoteSuccessThenCrash_ReclaimsSameCommand_AlreadyAppliedPublishes()
    {
        using var provider = new PostgreSqlTestScope();
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        factory.Clock.SetUtcNow(Now);
        var message = Message();
        await Seed(factory, message);
        var first = Assert.Single(await Claim(factory, Now));
        var iam = new RecordingIam(block: false);
        var command = JsonSerializer.Deserialize<AssociationAdminAccessCommand>(first.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        await iam.PrepareAssociationAdminAccessAsync(command.CommandId, command.AccountId, command.TenantId, default);
        // Simulated process loss: no completion is persisted, then a fresh dispatcher starts after expiry.
        factory.Clock.SetUtcNow(Now.Add(Lease));
        iam.BeforeCall = async () =>
        {
            var reclaimed = await Read(factory, message.EventId);
            Assert.NotNull(reclaimed.ClaimToken);
            Assert.NotEqual(first.ClaimToken, reclaimed.ClaimToken);
            Assert.Equal(first.Payload, reclaimed.Payload);
        };
        await using var fresh = factory.Services.CreateAsyncScope();
        var result = await Dispatcher(factory, fresh, iam).DispatchDueAsync(default);
        Assert.Equal(1, result.Published);
        Assert.Equal(0, result.Failed);
        Assert.Equal(new[] { message.EventId, message.EventId }, iam.Commands.ToArray());
        Assert.Equal(1, iam.AlreadyAppliedCount);
        var published = await Read(factory, message.EventId);
        Assert.Equal(OutboxMessageStatus.PUBLISHED, published.Status);
        Assert.Equal(0, published.RetryCount);
        Assert.Null(published.ClaimToken);
        Assert.Null(published.LeaseUntil);
        Assert.Null(published.NextAttemptAt);
    }

    [PostgreSqlFact]
    public async Task TransientThenTerminalFailure_ClearsClaims_RetryUsesNewToken_TerminalNeverReclaims()
    {
        using var provider = new PostgreSqlTestScope();
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        factory.Clock.SetUtcNow(Now);
        var message = Message(activate: true);
        await Seed(factory, message);
        Guid? firstToken = null;
        var iam = new RecordingIam(block: false)
        {
            BeforeCall = async () =>
            {
                firstToken = (await Read(factory, message.EventId)).ClaimToken;
                throw new ServiceUnavailableException("Simulated IAM unavailable.");
            }
        };
        await using (var firstScope = factory.Services.CreateAsyncScope())
            Assert.Equal(1, (await Dispatcher(factory, firstScope, iam).DispatchDueAsync(default)).Failed);
        var transient = await Read(factory, message.EventId);
        Assert.NotNull(firstToken);
        Assert.Equal(OutboxMessageStatus.FAILED, transient.Status);
        Assert.Equal(1, transient.RetryCount);
        Assert.Equal(Now.AddSeconds(5), transient.NextAttemptAt);
        Assert.Null(transient.ClaimToken);
        Assert.Null(transient.LeaseUntil);
        Assert.Empty(await Claim(factory, Now.AddSeconds(4)));
        factory.Clock.SetUtcNow(transient.NextAttemptAt!.Value);
        iam.BeforeCall = async () =>
        {
            var retry = await Read(factory, message.EventId);
            Assert.NotNull(retry.ClaimToken);
            Assert.NotEqual(firstToken, retry.ClaimToken);
            using var payload = JsonDocument.Parse(retry.Payload);
            Assert.Equal(message.EventId, payload.RootElement.GetProperty("commandId").GetGuid());
            Assert.False(payload.RootElement.TryGetProperty("claimToken", out _));
            Assert.False(payload.RootElement.TryGetProperty("leaseUntil", out _));
            throw new IamCommandRejectedException("ROLE_ALREADY_ASSIGNED");
        };
        await using (var retryScope = factory.Services.CreateAsyncScope())
            Assert.Equal(1, (await Dispatcher(factory, retryScope, iam).DispatchDueAsync(default)).Failed);
        var terminal = await Read(factory, message.EventId);
        Assert.Equal(OutboxMessageStatus.FAILED, terminal.Status);
        Assert.Equal(2, terminal.RetryCount);
        Assert.Contains("ROLE_ALREADY_ASSIGNED", terminal.LastError);
        Assert.Null(terminal.NextAttemptAt);
        Assert.Null(terminal.ClaimToken);
        Assert.Null(terminal.LeaseUntil);
        await using var fresh = factory.Services.CreateAsyncScope();
        Assert.Empty(await fresh.ServiceProvider.GetRequiredService<IOutboxMessageRepository>()
            .ClaimDueAsync(Now.AddYears(1), 20, 100, Lease, default));
        Assert.Equal(new[] { message.EventId, message.EventId }, iam.Commands.ToArray());
    }

    private static OutboxMessage Message(bool activate = false) => AssociationAdminAccessRequest.Create(
        activate ? IntegrationEventTypes.AssociationAdminAccessActivationRequested : IntegrationEventTypes.AssociationAdminAccessPreparationRequested,
        Guid.NewGuid(), Guid.NewGuid(), Now.AddDays(-1));

    private static async Task Seed(PlatformTenantWebApplicationFactory factory, params OutboxMessage[] messages)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.True(db.Database.IsNpgsql());
        db.OutboxMessages.AddRange(messages);
        await db.SaveChangesAsync();
    }

    private static async Task<OutboxMessage> Read(PlatformTenantWebApplicationFactory factory, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>()
            .OutboxMessages.AsNoTracking().SingleAsync(m => m.EventId == id);
    }

    private static async Task<IReadOnlyList<OutboxMessage>> Claim(PlatformTenantWebApplicationFactory factory,
        DateTimeOffset now, int batchSize = 1, CancellationToken cancellationToken = default)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>()
            .ClaimDueAsync(now, batchSize, 8, Lease, cancellationToken);
    }

    private static IamOutboxDispatcher Dispatcher(PlatformTenantWebApplicationFactory factory, AsyncServiceScope scope, IIamTenantAccessService iam) =>
        new(scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>(), iam, factory.Clock,
            Options.Create(new OutboxProcessorOptions { BatchSize = 1 }), NullLogger<IamOutboxDispatcher>.Instance);

    private sealed class ClaimBarrier : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;
        public int Arrivals => _arrivals;
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (!command.CommandText.Contains("FOR UPDATE SKIP LOCKED", StringComparison.Ordinal)) return result;
            Assert.NotEmpty(command.Parameters);
            if (Interlocked.Increment(ref _arrivals) == 2) _ready.TrySetResult();
            await _ready.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            return result;
        }
    }

    private sealed class RecordingIam(bool block) : IIamTenantAccessService
    {
        private readonly ConcurrentDictionary<Guid, byte> _applied = new();
        private int _activeCalls;
        private int _alreadyAppliedCount;
        public ConcurrentQueue<Guid> Commands { get; } = new();
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Func<Task>? BeforeCall { get; set; }
        public int ActiveCalls => _activeCalls;
        public int MaximumConcurrency { get; private set; }
        public int AlreadyAppliedCount => _alreadyAppliedCount;

        public async Task PrepareAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken cancellationToken)
        {
            var active = Interlocked.Increment(ref _activeCalls);
            lock (_applied) MaximumConcurrency = Math.Max(MaximumConcurrency, active);
            Commands.Enqueue(commandId);
            Entered.TrySetResult();
            try
            {
                if (BeforeCall is not null) await BeforeCall();
                if (block) await Release.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
                var applied = _applied.TryAdd(commandId, 0);
                if (!applied) Interlocked.Increment(ref _alreadyAppliedCount);
                IamTenantAccessFailureClassifier.EnsureSuccess(new AssociationAdminAccessResponse
                {
                    Succeeded = applied,
                    AlreadyApplied = !applied
                });
            }
            finally { Interlocked.Decrement(ref _activeCalls); }
        }

        public Task ActivateAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken cancellationToken) =>
            PrepareAssociationAdminAccessAsync(commandId, accountId, tenantId, cancellationToken);
    }
}
