using System.Data.Common;
using System.Diagnostics;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Infrastructure.External;
using BizConnect.B2BNetworking.Infrastructure.Messaging;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Xunit.Abstractions;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed partial class NetworkingTests
{
    private sealed class Commands : DbCommandInterceptor
    {
        public int Reads;
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            Reads++;
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task RepeatedDirectoryPagePreservesMembershipAndMeasuresDuplicateWork()
    {
        var commands = new Commands();
        await using var db = new B2BNetworkingDbContext(new DbContextOptionsBuilder<B2BNetworkingDbContext>()
            .UseNpgsql(fixture.ConnectionString).AddInterceptors(commands).Options);
        var inbox = new IntegrationEventProcessor(db, new SystemClock(), NullLogger<IntegrationEventProcessor>.Instance);
        var authority = new CompanyAuthority(null!, db, inbox, new ProjectionStore(db), null!);
        var tenant = Guid.NewGuid();
        var now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var page = Enumerable.Range(0, 100).Select(i => new CompanySnapshot(Guid.NewGuid(), "Fixture " + i, null, null,
            "ACTIVE", 1, now, [], [new(Guid.NewGuid(), tenant, null, "ACTIVE", 1, now)])).ToArray();
        Task Apply() => authority.ApplyPageAsync(page, default);
        await Apply();
        foreach (var batch in new[] { false, true })
        {
            var samples = new List<double>();
            var counts = new List<int>();
            for (var i = 0; i < 30; i++)
            {
                db.ChangeTracker.Clear();
                commands.Reads = 0;
                var timer = Stopwatch.StartNew();
                if (batch) await Apply();
                else foreach (var row in page) await authority.ApplyAsync(row, default);
                samples.Add(timer.Elapsed.TotalMilliseconds);
                counts.Add(commands.Reads);
            }
            output.WriteLine($"batch={batch}; duplicate-page-ms=" + string.Join(",", samples.Select(x => x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture))));
            output.WriteLine($"batch={batch}; duplicate-page-reads=" + string.Join(",", counts));
            Assert.All(counts, count => Assert.Equal(batch ? 1 : 100, count));
        }
        Assert.Equal(100, await db.Memberships.CountAsync(x => x.TenantId == tenant));
        var changed = page[0] with { Memberships = [page[0].Memberships[0] with { Status = "SUSPENDED", SourceVersion = 2 }] };
        page[0] = changed;
        await Apply();
        db.ChangeTracker.Clear();
        Assert.Equal("SUSPENDED", (await db.Memberships.FindAsync(changed.Memberships[0].MembershipId))!.Status);
        var companyEvents = await db.Inbox.Where(x => x.AggregateId == changed.CompanyId).ToListAsync();
        var corrupted = companyEvents.Single(x => x.Payload.Contains("SUSPENDED", StringComparison.Ordinal));
        corrupted.Payload = "{\"fixture\":\"different content under the same event id\"}";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var collision = await Assert.ThrowsAsync<RequestFailure>(Apply);
        Assert.Equal("PROJECTION_EVENT_ID_COLLISION", collision.Code);
    }
}
