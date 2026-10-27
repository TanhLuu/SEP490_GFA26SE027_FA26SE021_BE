using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence;

public sealed class EngagementNarrativeJobs(InsightsAuditDbContext db, TimeProvider clock) : IEngagementNarrativeJobs
{
    private DateTimeOffset Now => clock.GetUtcNow();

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
            ReportingRules.Require(existing.CompanyId == company, "AI_ANALYSIS_REQUEST_CONFLICT", 409);
            await tx.CommitAsync(ct); return View(existing);
        }
        var pending = await db.EngagementNarrativeJobs.CountAsync(x => x.TenantId == tenant && x.RequestedByAccountId == actor && (x.Status == EngagementJobStatus.QUEUED || x.Status == EngagementJobStatus.RUNNING), ct);
        ReportingRules.Require(pending < 3, "AI_ANALYSIS_QUEUE_LIMIT", 429);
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
        var now = Now; var until = now.AddSeconds(90);
        // SKIP LOCKED and the token predicate fence workers from completing another host's lease.
        var rows = await db.EngagementNarrativeJobs.FromSqlInterpolated($"""
            WITH candidate AS (
                SELECT job_id FROM "EngagementNarrativeJob"
                WHERE status = {EngagementJobStatus.QUEUED.ToString()} OR (status = {EngagementJobStatus.RUNNING.ToString()} AND lease_until < {now})
                ORDER BY requested_at LIMIT 1 FOR UPDATE SKIP LOCKED
            )
            UPDATE "EngagementNarrativeJob" AS job
            SET status={EngagementJobStatus.RUNNING.ToString()}, lease_token={leaseToken}, lease_until={until},
                started_at=COALESCE(job.started_at,{now}), attempts=job.attempts+1
            FROM candidate WHERE job.job_id=candidate.job_id RETURNING job.*
            """).AsNoTracking().ToListAsync(ct);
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
        ReportingRules.Require(Encoding.UTF8.GetByteCount(preparation.InteractionSummaryJson) <= 16384 && preparation.SubjectVersion.Length == 64 && preparation.ExpectedLevel is "LOW" or "MEDIUM" or "HIGH" or "UNKNOWN", "AI_CONTRACT_INVALID", 503);
        var now = Now;
        return await db.EngagementNarrativeJobs.Where(x => x.JobId == jobId && x.Status == EngagementJobStatus.RUNNING && x.LeaseToken == leaseToken && x.LeaseUntil > now && x.PreparedSummaryJson == null)
            .ExecuteUpdateAsync(x => x.SetProperty(j => j.PreparedSummaryJson, preparation.InteractionSummaryJson)
                .SetProperty(j => j.SubjectVersion, preparation.SubjectVersion).SetProperty(j => j.ExpectedLevel, preparation.ExpectedLevel), ct) == 1;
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
