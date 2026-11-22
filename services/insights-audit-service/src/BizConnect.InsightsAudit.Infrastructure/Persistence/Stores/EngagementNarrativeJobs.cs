using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class EngagementNarrativeJobs(InsightsAuditDbContext db, TimeProvider clock) : IEngagementNarrativeJobs
{
    private DateTimeOffset Now => clock.GetUtcNow();
    public const int MaxPendingPerAccount = 20;
    /// <summary>Analyses of one association running at once (worker lanes are shared by every association).</summary>
    public const int MaxRunningPerAssociation = 2;

    public async Task<EngagementNarrativeJobView> QueueAsync(Guid tenant, Guid company, Guid actor, Guid requestId, CancellationToken ct, EngagementNarrativePreparation? preparation = null)
    {
        // A local transaction serializes queue limits and duplicate clicks across all hosts.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lockBytes = SHA256.HashData(Encoding.UTF8.GetBytes($"engagement-narrative:{tenant:D}:{actor:D}"));
        var lockKey = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(lockBytes);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockKey})", ct);
        var existing = await db.EngagementNarrativeJobs.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.RequestedByAccountId == actor && x.ClientRequestId == requestId, ct);
        if (existing is not null)
        {
            ReportingRules.Require(existing.CompanyId == company, "AI_ANALYSIS_REQUEST_CONFLICT", InsightsFailureKind.Conflict);
            await tx.CommitAsync(ct); return View(existing);
        }
        var pending = await db.EngagementNarrativeJobs.CountAsync(x => x.TenantId == tenant && x.RequestedByAccountId == actor && (x.Status == EngagementJobStatus.QUEUED || x.Status == EngagementJobStatus.RUNNING), ct);
        // Jobs run in turn on the association's model slots, so an AA may queue a whole review session.
        ReportingRules.Require(pending < MaxPendingPerAccount, "AI_ANALYSIS_QUEUE_LIMIT", InsightsFailureKind.RateLimited);
        var job = new EngagementNarrativeJob { JobId = Guid.NewGuid(), TenantId = tenant, CompanyId = company,
            RequestedByAccountId = actor, ClientRequestId = requestId, RequestedAt = Now,
            PreparedSummaryJson = preparation?.InteractionSummaryJson, SubjectVersion = preparation?.SubjectVersion, ExpectedLevel = preparation?.ExpectedLevel };
        db.EngagementNarrativeJobs.Add(job);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return View(job);
    }

    public async Task<EngagementNarrativeJobView?> GetAsync(Guid tenant, Guid actor, Guid jobId, CancellationToken ct)
    {
        var job = await db.EngagementNarrativeJobs.AsNoTracking().SingleOrDefaultAsync(x => x.JobId == jobId && x.TenantId == tenant && x.RequestedByAccountId == actor, ct);
        return job is null ? null : View(job);
    }

    public async Task<EngagementNarrativeJob?> ClaimAsync(Guid leaseToken, CancellationToken ct)
    {
        // Serialize the short admission decision, not AI execution. A separate statement after
        // the lock sees preceding claims at READ COMMITTED; a single CTE lock would keep a stale snapshot.
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(714900580021)", ct);
        var now = Now; var until = now.AddSeconds(90);
        // SKIP LOCKED and the token predicate fence workers from completing another host's lease.
        // Each association has its own queue: the next job comes from the association with the fewest jobs running
        // (then the oldest request), and none runs more than MaxRunningPerAssociation at once, so one association's
        // batch never holds every worker lane while another association waits.
        var rows = await db.EngagementNarrativeJobs.FromSqlInterpolated($"""
            WITH running AS (
                SELECT tenant_id, count(*) AS jobs FROM "EngagementNarrativeJob"
                WHERE status = {EngagementJobStatus.RUNNING.ToString()} AND lease_until >= {now}
                GROUP BY tenant_id
            ), candidate AS (
                SELECT job.job_id FROM "EngagementNarrativeJob" job
                LEFT JOIN running ON running.tenant_id = job.tenant_id
                WHERE (job.status = {EngagementJobStatus.QUEUED.ToString()} OR (job.status = {EngagementJobStatus.RUNNING.ToString()} AND job.lease_until < {now}))
                  AND COALESCE(running.jobs, 0) < {MaxRunningPerAssociation}
                ORDER BY COALESCE(running.jobs, 0), job.requested_at LIMIT 1 FOR UPDATE OF job SKIP LOCKED
            )
            UPDATE "EngagementNarrativeJob" AS job
            SET status={EngagementJobStatus.RUNNING.ToString()}, lease_token={leaseToken}, lease_until={until},
                started_at=COALESCE(job.started_at,{now}), attempts=job.attempts+1
            FROM candidate WHERE job.job_id=candidate.job_id RETURNING job.*
            """).AsNoTracking().ToListAsync(ct);
        await transaction.CommitAsync(ct);
        return rows.SingleOrDefault();
    }

    public async Task<bool> RenewAsync(Guid jobId, Guid leaseToken, CancellationToken ct)
    {
        var now = Now; var until = now.AddSeconds(90);
        return await db.EngagementNarrativeJobs.Where(x => x.JobId == jobId && x.Status == EngagementJobStatus.RUNNING && x.LeaseToken == leaseToken && x.LeaseUntil > now)
            .ExecuteUpdateAsync(x => x.SetProperty(j => j.LeaseUntil, until), ct) == 1;
    }

    public async Task<bool> PrepareAsync(Guid jobId, Guid leaseToken, EngagementNarrativePreparation preparation, CancellationToken ct)
    {
        ReportingRules.Require(Encoding.UTF8.GetByteCount(preparation.InteractionSummaryJson) <= 16384 && preparation.SubjectVersion.Length == 64 && preparation.ExpectedLevel is "LOW" or "MEDIUM" or "HIGH" or "UNKNOWN", "AI_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
        var now = Now;
        return await db.EngagementNarrativeJobs.Where(x => x.JobId == jobId && x.Status == EngagementJobStatus.RUNNING && x.LeaseToken == leaseToken && x.LeaseUntil > now && x.PreparedSummaryJson == null)
            .ExecuteUpdateAsync(x => x.SetProperty(j => j.PreparedSummaryJson, preparation.InteractionSummaryJson)
                .SetProperty(j => j.SubjectVersion, preparation.SubjectVersion).SetProperty(j => j.ExpectedLevel, preparation.ExpectedLevel), ct) == 1;
    }

    public async Task<bool> DeferAsync(Guid jobId, Guid leaseToken, TimeSpan delay, TimeSpan maxWait, CancellationToken ct)
    {
        var now = Now; var oldest = now - maxWait;
        // A fresh token fences the deferring worker; the expired lease makes any lane claim the job after the delay.
        return await db.EngagementNarrativeJobs.Where(x => x.JobId == jobId && x.Status == EngagementJobStatus.RUNNING && x.LeaseToken == leaseToken
                && x.LeaseUntil > now && x.RequestedAt > oldest)
            .ExecuteUpdateAsync(x => x.SetProperty(j => j.LeaseToken, Guid.NewGuid()).SetProperty(j => j.LeaseUntil, now + delay)
                .SetProperty(j => j.Attempts, j => j.Attempts - 1), ct) == 1;
    }

    public async Task CompleteAsync(Guid jobId, Guid leaseToken, EngagementNarrativeView? result, string? error, CancellationToken ct)
    {
        var assessment=result?.Assessment is not null && result.Facts is not null
            ? System.Text.Json.JsonSerializer.Serialize(new StoredMemberAssessment(MemberAssessmentContract.Version,result.Facts,result.Assessment),MemberAssessmentContract.Json) : null;
        var now = Now;
        await db.EngagementNarrativeJobs.Where(x => x.JobId == jobId && x.Status == EngagementJobStatus.RUNNING && x.LeaseToken == leaseToken && x.LeaseUntil > now)
            .ExecuteUpdateAsync(x => x.SetProperty(j => j.Status, result == null ? EngagementJobStatus.FAILED : EngagementJobStatus.SUCCEEDED)
                .SetProperty(j => j.CompletedAt, now).SetProperty(j => j.LeaseToken, (Guid?)null).SetProperty(j => j.LeaseUntil, (DateTimeOffset?)null)
                .SetProperty(j => j.AnalysisId, result == null ? (Guid?)null : result.AnalysisId)
                .SetProperty(j => j.EngagementLevel, result == null ? null : result.EngagementLevel)
                .SetProperty(j => j.RationaleText, result == null ? null : result.RationaleText)
                .SetProperty(j => j.AssessmentJson, assessment)
                .SetProperty(j => j.Duplicate, result == null ? (bool?)null : result.Duplicate).SetProperty(j => j.ErrorCode, error)
                .SetProperty(j => j.RationaleSource, result == null ? null : result.Source), ct);
    }

    private static EngagementNarrativeJobView View(EngagementNarrativeJob job)
    {
        var stored=MemberAssessmentContract.Read(job.AssessmentJson);
        return new(job.JobId,job.TenantId,job.CompanyId,job.Status,job.RequestedAt,job.StartedAt,job.CompletedAt,
            job.Status is EngagementJobStatus.QUEUED or EngagementJobStatus.RUNNING?1:0,
            job.Status==EngagementJobStatus.SUCCEEDED?new(job.AnalysisId!.Value,job.EngagementLevel!,job.RationaleText!,job.Duplicate!.Value,job.RationaleSource??RationaleSource.AI,stored?.Assessment,stored?.Facts):null,
            job.ErrorCode,MemberAssessmentContract.Financial(job.PreparedSummaryJson));
    }
}
