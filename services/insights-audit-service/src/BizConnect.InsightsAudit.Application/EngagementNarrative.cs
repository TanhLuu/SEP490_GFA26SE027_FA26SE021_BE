using MediatR;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;

namespace BizConnect.InsightsAudit.Application;

public sealed record EngagementNarrativeView(Guid AnalysisId, string EngagementLevel, string RationaleText, bool Duplicate,
    RationaleSource Source = RationaleSource.AI, MemberAssessment? Assessment = null, MemberAssessmentFacts? Facts = null);
public sealed record EngagementNarrativePreparation(string InteractionSummaryJson, string SubjectVersion, string ExpectedLevel);
public interface IEngagementNarrative
{
    Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct);
    Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct);
    Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct);
}
public sealed record EngagementNarrativeJobView(Guid JobId, Guid TenantId, Guid CompanyId, EngagementJobStatus Status,
    DateTimeOffset RequestedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt,
    int RetryAfterSeconds, EngagementNarrativeView? Result, string? ErrorCode, bool RequiresFinancialRead = false);
public sealed record QueueEngagementNarrative(Guid TenantId, Guid CompanyId, Guid ClientRequestId) : IRequest<EngagementNarrativeJobView>;
public sealed record GetEngagementNarrativeJob(Guid TenantId, Guid JobId) : IRequest<EngagementNarrativeJobView>;
public interface IEngagementNarrativeJobs
{
    Task<EngagementNarrativeJobView> QueueAsync(Guid tenant, Guid company, Guid actor, Guid requestId, CancellationToken ct, EngagementNarrativePreparation? preparation = null);
    Task<EngagementNarrativeJobView?> GetAsync(Guid tenant, Guid actor, Guid jobId, CancellationToken ct);
    Task<EngagementNarrativeJob?> ClaimAsync(Guid leaseToken, CancellationToken ct);
    Task<bool> RenewAsync(Guid jobId, Guid leaseToken, CancellationToken ct);
    Task<bool> PrepareAsync(Guid jobId, Guid leaseToken, EngagementNarrativePreparation preparation, CancellationToken ct);
    Task CompleteAsync(Guid jobId, Guid leaseToken, EngagementNarrativeView? result, string? error, CancellationToken ct);
    /// <summary>Puts a leased job back for a later attempt without spending one of its recovery attempts.
    /// False when the lease was lost or the job has waited longer than <paramref name="maxWait"/>.</summary>
    Task<bool> DeferAsync(Guid jobId, Guid leaseToken, TimeSpan delay, TimeSpan maxWait, CancellationToken ct);
}
/// <summary>Wakes idle narrative workers in this process as soon as a job is queued; other hosts still poll.</summary>
public sealed class EngagementNarrativeWakeup
{
    private TaskCompletionSource signal = New();
    private static TaskCompletionSource New() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>Completes on the next <see cref="Notify"/>. Read it before looking for work so no wakeup is missed.</summary>
    public Task Next => Volatile.Read(ref signal).Task;
    public void Notify() => Interlocked.Exchange(ref signal, New()).TrySetResult();
}
public sealed class EngagementNarrativeJobHandler(ICurrentActor actor, IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy,
    EngagementNarrativeWakeup? wakeup = null, IEngagementAssessmentFacts? facts = null)
    : IRequestHandler<QueueEngagementNarrative, EngagementNarrativeJobView>, IRequestHandler<GetEngagementNarrativeJob, EngagementNarrativeJobView>
{
    public async Task<EngagementNarrativeJobView> Handle(QueueEngagementNarrative request, CancellationToken ct)
    {
        var account = ReportingService.RequireMemberSupportAuthorization(actor, request.TenantId);
        ReportingRules.Require(request.TenantId != Guid.Empty && request.CompanyId != Guid.Empty && request.ClientRequestId != Guid.Empty, "INVALID_SUBJECT");
        var financial = actor.Permissions.Contains("INSIGHTS_FINANCIAL_READ");
        var snapshot = facts is null ? null : await facts.ReadAsync(request.TenantId, request.CompanyId, financial, request.ClientRequestId, ct);
        var preparation = snapshot is null ? null : MemberAssessmentContract.Prepare(snapshot);
        var job = await jobs.QueueAsync(request.TenantId, request.CompanyId, account, request.ClientRequestId, ct, preparation);
        if (job.Status == EngagementJobStatus.QUEUED) wakeup?.Notify();
        return await ProtectResultAsync(job, ct);
    }
    public async Task<EngagementNarrativeJobView> Handle(GetEngagementNarrativeJob request, CancellationToken ct)
    {
        var account = ReportingService.RequireMemberSupportAuthorization(actor, request.TenantId);
        var job = await jobs.GetAsync(request.TenantId, account, request.JobId, ct) ?? throw new InsightsFailure(404, "AI_ANALYSIS_JOB_NOT_FOUND");
        return await ProtectResultAsync(job, ct);
    }
    private async Task<EngagementNarrativeJobView> ProtectResultAsync(EngagementNarrativeJobView job, CancellationToken ct)
    {
        ReportingRules.Require(!job.RequiresFinancialRead || actor.Permissions.Contains("INSIGHTS_FINANCIAL_READ"), "FORBIDDEN", 403);
        // Queued status is local and fast. A completed result must still be covered by the current subscription.
        if (job.Status == EngagementJobStatus.SUCCEEDED)
        {
            await policy.RequireAsync(job.TenantId, "ADVANCED_ANALYTICS", ct);
        }
        return job;
    }
}
public sealed class EngagementNarrativeJobRunner(IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy, IEngagementNarrative narrative)
{
    // AI_BUSY means every model slot of the association's provider is taken (or its monthly allowance is fully
    // in flight). The job waits its turn instead of failing; after this long in the queue it fails with AI_BUSY.
    public static readonly TimeSpan BusyRetryDelay = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan BusyMaxWait = TimeSpan.FromMinutes(15);

    public async Task RunAsync(EngagementNarrativeJob job, Guid leaseToken, CancellationToken ct)
    {
        EngagementNarrativePreparation? prepared = null;
        try
        {
            ReportingRules.Require(job.Attempts <= 5, "AI_ANALYSIS_RECOVERY_EXHAUSTED", 503);
            await policy.RequireAsync(job.TenantId, "ADVANCED_ANALYTICS", ct);
            prepared = job.PreparedSummaryJson is null
                ? await narrative.PrepareAsync(job.TenantId, job.CompanyId, job.JobId, ct)
                : new EngagementNarrativePreparation(job.PreparedSummaryJson, job.SubjectVersion!, job.ExpectedLevel!);
            if (job.PreparedSummaryJson is null && !await jobs.PrepareAsync(job.JobId, leaseToken, prepared, ct)) return;
            var result = await narrative.AnalyzePreparedAsync(job.TenantId, job.CompanyId, job.JobId, prepared, ct);
            await jobs.CompleteAsync(job.JobId, leaseToken, result, null, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (InsightsFailure error)
        {
            var code = PublicError(error.Code);
            if (code == "AI_BUSY" && await jobs.DeferAsync(job.JobId, leaseToken, BusyRetryDelay, BusyMaxWait, ct)) return;
            await FailAsync(job, leaseToken, code, ct);
        }
        catch { await FailAsync(job, leaseToken, "AI_DEPENDENCY_UNAVAILABLE", ct); }
    }

    // A provider failure must never turn fixed scoring text into an AI recommendation.
    private Task FailAsync(EngagementNarrativeJob job, Guid leaseToken, string code, CancellationToken ct)
        => jobs.CompleteAsync(job.JobId, leaseToken, null, code, ct);

    // No exception messages, raw downstream responses or provider details enter the status endpoint.
    private static string PublicError(string code) => code switch
    {
        "PACKAGE_CAPABILITY_DISABLED" or "AI_ENTITLEMENT_DENIED" or "PACKAGE_DEPENDENCY_UNAVAILABLE" or
        "PLATFORM_CAPABILITY_INVALID" or "ENGAGEMENT_DATA_INSUFFICIENT" or "AI_CONTEXT_NOT_FOUND" or
        "AI_ANALYSIS_LIMIT_REACHED" or "AI_PROVIDER_TIMEOUT" or "AI_DEPENDENCY_TIMEOUT" or
        "AI_PROVIDER_INVALID_RESPONSE" or "AI_ENGAGEMENT_INVALID_RESPONSE" or "AI_MODEL_NOT_CONFIGURED" or
        "AI_PROVIDER_UNAVAILABLE" or "AI_PROVIDER_REJECTED" or "AI_BUSY" or
        "AI_CONTEXT_PERSISTENCE_UNAVAILABLE" or "SOURCE_UNAVAILABLE" or "SOURCE_CONTRACT_INVALID" or
        "AI_SCOPE_MISMATCH" or "AI_CONTRACT_INVALID" or "AI_ANALYSIS_RECOVERY_EXHAUSTED" => code,
        _ => "AI_DEPENDENCY_UNAVAILABLE"
    };
}
