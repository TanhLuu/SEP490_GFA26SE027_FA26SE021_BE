using MediatR;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;

namespace BizConnect.InsightsAudit.Application;

public sealed record EngagementNarrativeView(Guid AnalysisId, string EngagementLevel, string RationaleText, bool Duplicate,
    string Source = "AI");
public sealed record EngagementNarrativePreparation(string InteractionSummaryJson, string SubjectVersion, string ExpectedLevel);
/// <summary>The stored activity result shown to administrators; explanations describe exactly this result.</summary>
public interface IEngagementRiskSnapshot
{
    Task<EngagementRiskProjection?> CurrentAsync(Guid tenant, Guid company, CancellationToken ct);
}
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
    EngagementNarrativeWakeup? wakeup = null)
    : IRequestHandler<QueueEngagementNarrative, EngagementNarrativeJobView>, IRequestHandler<GetEngagementNarrativeJob, EngagementNarrativeJobView>
{
    public async Task<EngagementNarrativeJobView> Handle(QueueEngagementNarrative request, CancellationToken ct)
    {
        var account = ReportingService.RequireAuthorization(actor, request.TenantId, "INSIGHTS_REPORT_READ");
        ReportingRules.Require(request.TenantId != Guid.Empty && request.CompanyId != Guid.Empty && request.ClientRequestId != Guid.Empty, "INVALID_SUBJECT");
        var job = await jobs.QueueAsync(request.TenantId, request.CompanyId, account, request.ClientRequestId, ct);
        if (job.Status == "QUEUED") wakeup?.Notify();
        return await ProtectResultAsync(job, ct);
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
        EngagementNarrativePreparation? prepared = null;
        try
        {
            ReportingRules.Require(job.Attempts <= 5, "AI_ANALYSIS_RECOVERY_EXHAUSTED", 503);
            await policy.RequireAsync(job.TenantId, "ADVANCED_ANALYTICS", ct);
            await policy.RequireAsync(job.TenantId, "AI_ACCESS", ct);
            prepared = job.PreparedSummaryJson is null
                ? await narrative.PrepareAsync(job.TenantId, job.CompanyId, job.JobId, ct)
                : new EngagementNarrativePreparation(job.PreparedSummaryJson, job.SubjectVersion!, job.ExpectedLevel!);
            if (job.PreparedSummaryJson is null && !await jobs.PrepareAsync(job.JobId, leaseToken, prepared, ct)) return;
            var result = await narrative.AnalyzePreparedAsync(job.TenantId, job.CompanyId, job.JobId, prepared, ct);
            await jobs.CompleteAsync(job.JobId, leaseToken, result, null, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (InsightsFailure error) { await FailAsync(job, leaseToken, prepared, PublicError(error.Code), ct); }
        catch { await FailAsync(job, leaseToken, prepared, "AI_DEPENDENCY_UNAVAILABLE", ct); }
    }

    /// <summary>
    /// When the model failed to write an acceptable explanation, the administrator still gets one: the scoring summary
    /// behind the score on screen (always Vietnamese and exact), marked as rule-based. Package, quota and data
    /// refusals are reported as errors, never replaced.
    /// </summary>
    private async Task FailAsync(EngagementNarrativeJob job, Guid leaseToken, EngagementNarrativePreparation? prepared, string code, CancellationToken ct)
    {
        var fallback = code is "AI_ENGAGEMENT_INVALID_RESPONSE" or "AI_PROVIDER_INVALID_RESPONSE" or "AI_PROVIDER_TIMEOUT"
            or "AI_DEPENDENCY_TIMEOUT" or "AI_PROVIDER_UNAVAILABLE" or "AI_DEPENDENCY_UNAVAILABLE" or "AI_PROVIDER_REJECTED"
            or "AI_PROVIDER_CAPACITY_EXCEEDED" or "AI_MODEL_NOT_CONFIGURED" or "AI_CONTRACT_INVALID"
            ? RuleRationale(job, prepared) : null;
        await jobs.CompleteAsync(job.JobId, leaseToken, fallback, fallback is null ? code : null, ct);
    }

    private static EngagementNarrativeView? RuleRationale(EngagementNarrativeJob job, EngagementNarrativePreparation? prepared)
    {
        if (prepared is null) return null;
        try
        {
            using var summary = System.Text.Json.JsonDocument.Parse(prepared.InteractionSummaryJson);
            var evidence = summary.RootElement.TryGetProperty("evidence", out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
                ? value.GetString() : null;
            return string.IsNullOrWhiteSpace(evidence) ? null
                : new EngagementNarrativeView(job.JobId, prepared.ExpectedLevel, evidence.Trim(), false, "RULES");
        }
        catch (System.Text.Json.JsonException) { return null; }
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
