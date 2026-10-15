using MediatR;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;

namespace BizConnect.InsightsAudit.Application;

public sealed record EngagementNarrativeView(Guid AnalysisId, string EngagementLevel, string RationaleText, bool Duplicate);
public sealed record EngagementNarrativePreparation(string InteractionSummaryJson, string SubjectVersion, string ExpectedLevel);
public interface IEngagementNarrative
{
    Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct);
    Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct);
    Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct);
}
public sealed record EngagementNarrativeJobView(Guid JobId, Guid TenantId, Guid CompanyId, string Status,
    DateTimeOffset RequestedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt,
    int RetryAfterSeconds, EngagementNarrativeView? Result, string? ErrorCode);
public sealed record QueueEngagementNarrative(Guid TenantId, Guid CompanyId, Guid ClientRequestId) : IRequest<EngagementNarrativeJobView>;
public sealed record GetEngagementNarrativeJob(Guid TenantId, Guid JobId) : IRequest<EngagementNarrativeJobView>;
public interface IEngagementNarrativeJobs
{
    Task<EngagementNarrativeJobView> QueueAsync(Guid tenant, Guid company, Guid actor, Guid requestId, CancellationToken ct);
    Task<EngagementNarrativeJobView?> GetAsync(Guid tenant, Guid actor, Guid jobId, CancellationToken ct);
    Task<EngagementNarrativeJob?> ClaimAsync(Guid leaseToken, CancellationToken ct);
    Task<bool> RenewAsync(Guid jobId, Guid leaseToken, CancellationToken ct);
    Task<bool> PrepareAsync(Guid jobId, Guid leaseToken, EngagementNarrativePreparation preparation, CancellationToken ct);
    Task CompleteAsync(Guid jobId, Guid leaseToken, EngagementNarrativeView? result, string? error, CancellationToken ct);
}
public sealed class EngagementNarrativeJobHandler(ICurrentActor actor, IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy)
    : IRequestHandler<QueueEngagementNarrative, EngagementNarrativeJobView>, IRequestHandler<GetEngagementNarrativeJob, EngagementNarrativeJobView>
{
    public async Task<EngagementNarrativeJobView> Handle(QueueEngagementNarrative request, CancellationToken ct)
    {
        var account = ReportingService.RequireAuthorization(actor, request.TenantId, "INSIGHTS_REPORT_READ");
        ReportingRules.Require(request.TenantId != Guid.Empty && request.CompanyId != Guid.Empty && request.ClientRequestId != Guid.Empty, "INVALID_SUBJECT");
        return await ProtectResultAsync(await jobs.QueueAsync(request.TenantId, request.CompanyId, account, request.ClientRequestId, ct), ct);
    }
    public async Task<EngagementNarrativeJobView> Handle(GetEngagementNarrativeJob request, CancellationToken ct)
    {
        var account = ReportingService.RequireAuthorization(actor, request.TenantId, "INSIGHTS_REPORT_READ");
        var job = await jobs.GetAsync(request.TenantId, account, request.JobId, ct) ?? throw new InsightsFailure(404, "AI_ANALYSIS_JOB_NOT_FOUND");
        return await ProtectResultAsync(job, ct);
    }
    private async Task<EngagementNarrativeJobView> ProtectResultAsync(EngagementNarrativeJobView job, CancellationToken ct)
    {
        // Queued status is local and fast. A completed result must still be covered by the current subscription.
        if (job.Status == "SUCCEEDED")
        {
            await policy.RequireAsync(job.TenantId, "ADVANCED_ANALYTICS", ct);
            await policy.RequireAsync(job.TenantId, "AI_ACCESS", ct);
        }
        return job;
    }
}
public sealed class EngagementNarrativeJobRunner(IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy, IEngagementNarrative narrative)
{
    public async Task RunAsync(EngagementNarrativeJob job, Guid leaseToken, CancellationToken ct)
    {
        try
        {
            ReportingRules.Require(job.Attempts <= 5, "AI_ANALYSIS_RECOVERY_EXHAUSTED", 503);
            await policy.RequireAsync(job.TenantId, "ADVANCED_ANALYTICS", ct);
            await policy.RequireAsync(job.TenantId, "AI_ACCESS", ct);
            var prepared = job.PreparedSummaryJson is null
                ? await narrative.PrepareAsync(job.TenantId, job.CompanyId, job.JobId, ct)
                : new EngagementNarrativePreparation(job.PreparedSummaryJson, job.SubjectVersion!, job.ExpectedLevel!);
            if (job.PreparedSummaryJson is null && !await jobs.PrepareAsync(job.JobId, leaseToken, prepared, ct)) return;
            var result = await narrative.AnalyzePreparedAsync(job.TenantId, job.CompanyId, job.JobId, prepared, ct);
            await jobs.CompleteAsync(job.JobId, leaseToken, result, null, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (InsightsFailure error) { await jobs.CompleteAsync(job.JobId, leaseToken, null, PublicError(error.Code), ct); }
        catch { await jobs.CompleteAsync(job.JobId, leaseToken, null, "AI_DEPENDENCY_UNAVAILABLE", ct); }
    }

    // No exception messages, raw downstream responses or provider details enter the status endpoint.
    private static string PublicError(string code) => code switch
    {
        "PACKAGE_CAPABILITY_DISABLED" or "AI_ENTITLEMENT_DENIED" or "PACKAGE_DEPENDENCY_UNAVAILABLE" or
        "PLATFORM_CAPABILITY_INVALID" or "ENGAGEMENT_DATA_INSUFFICIENT" or "AI_CONTEXT_NOT_FOUND" or
        "AI_TOKEN_BUDGET_EXCEEDED" or "AI_PROVIDER_TIMEOUT" or "AI_DEPENDENCY_TIMEOUT" or
        "AI_PROVIDER_INVALID_RESPONSE" or "AI_ENGAGEMENT_INVALID_RESPONSE" or "AI_MODEL_NOT_CONFIGURED" or
        "AI_PROVIDER_UNAVAILABLE" or "AI_PROVIDER_REJECTED" or "AI_PROVIDER_CAPACITY_EXCEEDED" or
        "AI_CONTEXT_PERSISTENCE_UNAVAILABLE" or "SOURCE_UNAVAILABLE" or "SOURCE_CONTRACT_INVALID" or
        "AI_SCOPE_MISMATCH" or "AI_CONTRACT_INVALID" or "AI_ANALYSIS_RECOVERY_EXHAUSTED" => code,
        _ => "AI_DEPENDENCY_UNAVAILABLE"
    };
}
