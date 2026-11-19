using System.Data.Common;
using System.Diagnostics;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace BizConnect.InsightsAudit.IntegrationTests;

public sealed class AuditIngestionTests(InsightsDatabase fixture, ITestOutputHelper output) : IClassFixture<InsightsDatabase>
{
    private static OwnerEvidence Evidence() => new(Guid.NewGuid(), "iam-service", "AccountLoggedIn", 1,
        null, "SECURITY", "AccountLoggedIn", "Account", Guid.NewGuid(), "SUCCESS", null, null,
        DateTimeOffset.UtcNow.AddMinutes(-1), "192.0.2.1");

    [Fact]
    public async Task NewPageSavesOnceAndAConflictingPageWritesNothing()
    {
        var saves = new SaveCounter();
        await using var db = new InsightsAuditDbContext(new DbContextOptionsBuilder<InsightsAuditDbContext>()
            .UseNpgsql(fixture.ConnectionString).AddInterceptors(saves).Options);
        var store = new AuditStore(db, TimeProvider.System);
        var page = Enumerable.Range(0, 100).Select(_ => Evidence()).ToArray();
        var watch = Stopwatch.StartNew();
        Assert.Equal(100, await store.IngestBatchAsync(page, default));
        Assert.Equal(1, saves.Count);
        output.WriteLine($"100 new events: one SaveChanges/{watch.Elapsed.TotalMilliseconds:F1}ms");
        var fresh = Evidence();
        var error = await Assert.ThrowsAsync<InsightsFailure>(() =>
            store.IngestBatchAsync([fresh, page[0] with { Action = "PasswordChanged" }], default));
        Assert.Equal("EVENT_REPLAY_CONFLICT", error.Code);
        Assert.False(await db.AuditEvents.AnyAsync(x => x.AuditEventId == fresh.EventId));
        Assert.Equal(1, saves.Count);
    }

    [Fact]
    public async Task ConcurrentOverlappingPagesAndSingleWriterRemainIdempotent()
    {
        var shared = Evidence();
        var first = Evidence();
        var second = Evidence();
        await using var db1 = fixture.Open();
        await using var db2 = fixture.Open();
        await using var db3 = fixture.Open();
        var results = await Task.WhenAll(
            new AuditStore(db1, TimeProvider.System).IngestBatchAsync([first, shared], default),
            new AuditStore(db2, TimeProvider.System).IngestBatchAsync([shared, second], default),
            Single());
        Assert.Equal(3, results.Sum());
        await using var read = fixture.Open();
        var ids = new[] { shared.EventId, first.EventId, second.EventId };
        Assert.Equal(3, await read.AuditEvents.CountAsync(x => ids.Contains(x.AuditEventId)));
        Assert.Equal(3, await read.Inbox.CountAsync(x => ids.Contains(x.EventId)));
        async Task<int> Single() => await new AuditStore(db3, TimeProvider.System).IngestAsync(shared, default) ? 1 : 0;
    }

    private sealed class SaveCounter : SaveChangesInterceptor
    {
        public int Count { get; private set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken ct = default)
        { Count++; return ValueTask.FromResult(result); }
    }

    [Fact]
    public async Task ReplayedPageUsesOneReadAndKeepsExactlyOneAuditEventPerId()
    {
        var commands = new CommandCounter();
        await using var db = new InsightsAuditDbContext(new DbContextOptionsBuilder<InsightsAuditDbContext>()
            .UseNpgsql(fixture.ConnectionString).AddInterceptors(commands).Options);
        var store = new AuditStore(db, TimeProvider.System);
        var page = Enumerable.Range(0, 100).Select(_ => Evidence()).ToArray();
        Assert.Equal(100, await store.IngestBatchAsync(page, default));

        commands.Count = 0;
        var watch = Stopwatch.StartNew();
        foreach (var evidence in page) Assert.False(await store.IngestAsync(evidence, default));
        var singleMilliseconds = watch.Elapsed.TotalMilliseconds;
        var singleCommands = commands.Count;

        commands.Count = 0;
        watch.Restart();
        Assert.Equal(0, await store.IngestBatchAsync(page, default));
        var batchMilliseconds = watch.Elapsed.TotalMilliseconds;
        Assert.Equal(1, commands.Count);
        Assert.True(singleCommands >= 200);
        output.WriteLine($"100 replays: single={singleCommands} SQL commands/{singleMilliseconds:F1}ms; batch=1 SQL command/{batchMilliseconds:F1}ms");
        var ids = page.Select(x => x.EventId).ToArray();
        Assert.Equal(100, await db.AuditEvents.CountAsync(x => ids.Contains(x.AuditEventId)));
        Assert.Equal(100, await db.Inbox.CountAsync(x => ids.Contains(x.EventId)));
    }

    [Fact]
    public async Task MixedBatchDeduplicatesNewEventsAndStillRejectsConflictingReplays()
    {
        await using var db = fixture.Open();
        var store = new AuditStore(db, TimeProvider.System);
        var old = Evidence();
        var added = Evidence();
        Assert.True(await store.IngestAsync(old, default));
        Assert.Equal(1, await store.IngestBatchAsync([old, added, added], default));
        Assert.Equal(0, await store.IngestBatchAsync([old, added], default));
        var error = await Assert.ThrowsAsync<InsightsFailure>(() =>
            store.IngestBatchAsync([old with { Action = "PasswordChanged" }], default));
        Assert.Equal("EVENT_REPLAY_CONFLICT", error.Code);
        Assert.Equal(InsightsFailureKind.Conflict, error.Kind);
        Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.AuditEventId == old.EventId || x.AuditEventId == added.EventId));
    }

    private sealed class CommandCounter : DbCommandInterceptor
    {
        public int Count { get; set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Count++; return ValueTask.FromResult(result); }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { Count++; return ValueTask.FromResult(result); }
        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
        { Count++; return ValueTask.FromResult(result); }
    }
}
