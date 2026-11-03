using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests;

public sealed partial class Report5PersistenceTests
{
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Concurrent_claims_enforce_each_association_limit_and_keep_other_associations_running()
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Guid.NewGuid(); var other = Guid.NewGuid();
        await using (var seed = fixture.Open())
        {
            foreach (var scope in new[] { tenant, other })
                for (var i = 0; i < 8; i++)
                    seed.EngagementNarrativeJobs.Add(new EngagementNarrativeJob {
                        JobId = Guid.NewGuid(), TenantId = scope, CompanyId = Guid.NewGuid(),
                        RequestedByAccountId = Guid.NewGuid(), ClientRequestId = Guid.NewGuid(), RequestedAt = now.AddSeconds(i),
                    });
            await seed.SaveChangesAsync();
        }
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var connected = 0;
        var claims = Enumerable.Range(0, 12).Select(async _ => {
            await using var db = fixture.Open();
            await db.Database.OpenConnectionAsync();
            if (Interlocked.Increment(ref connected) == 12) ready.SetResult();
            await start.Task;
            return await new EngagementNarrativeJobs(db, new Clock(now)).ClaimAsync(Guid.NewGuid(), default);
        }).ToArray();
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(30));
        start.SetResult();
        var results = (await Task.WhenAll(claims)).Where(job => job is not null).ToArray();
        Assert.Equal(4, results.Length);
        Assert.Equal(4, results.Select(job => job!.JobId).Distinct().Count());
        await using var check = fixture.Open();
        foreach (var scope in new[] { tenant, other })
        {
            Assert.Equal(EngagementNarrativeJobs.MaxRunningPerAssociation,
                await check.EngagementNarrativeJobs.CountAsync(job => job.TenantId == scope && job.Status == EngagementJobStatus.RUNNING));
            Assert.Equal(6, await check.EngagementNarrativeJobs.CountAsync(job => job.TenantId == scope && job.Status == EngagementJobStatus.QUEUED));
        }
        var first = results[0]!;
        Assert.False(await new EngagementNarrativeJobs(check, new Clock(now)).RenewAsync(first.JobId, Guid.NewGuid(), default));
        Assert.True(await new EngagementNarrativeJobs(check, new Clock(now)).RenewAsync(first.JobId, first.LeaseToken!.Value, default));
    }
}
