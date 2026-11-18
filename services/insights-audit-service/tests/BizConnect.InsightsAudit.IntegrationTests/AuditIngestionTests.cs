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
