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
