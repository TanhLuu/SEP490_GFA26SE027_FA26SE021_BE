using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RunEngagementNarrativeJob;

public sealed class RunEngagementNarrativeJobCommandHandler(IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy, IEngagementNarrative narrative)
    : IRequestHandler<RunEngagementNarrativeJobCommand, Unit>
{
    // AI_BUSY means every model slot of the association's provider is taken (or its monthly allowance is fully
    // in flight). The job waits its turn instead of failing; after this long in the queue it fails with AI_BUSY.
    public static readonly TimeSpan BusyRetryDelay = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan BusyMaxWait = TimeSpan.FromMinutes(15);

    public async Task<Unit> Handle(RunEngagementNarrativeJobCommand command, CancellationToken ct)
    {
        var (job, leaseToken) = (command.Job, command.LeaseToken);
        try
        {
            ReportingRules.Require(job.Attempts <= 5, "AI_ANALYSIS_RECOVERY_EXHAUSTED", InsightsFailureKind.Unavailable);
            await policy.RequireAsync(job.TenantId, "ADVANCED_ANALYTICS", ct);
            var prepared = job.PreparedSummaryJson is null
                ? await narrative.PrepareAsync(job.TenantId, job.CompanyId, job.JobId, ct)
                : new EngagementNarrativePreparation(job.PreparedSummaryJson, job.SubjectVersion!, job.ExpectedLevel!);
            if (job.PreparedSummaryJson is null && !await jobs.PrepareAsync(job.JobId, leaseToken, prepared, ct)) return Unit.Value;
            var result = await narrative.AnalyzePreparedAsync(job.TenantId, job.CompanyId, job.JobId, prepared, ct);
            await jobs.CompleteAsync(job.JobId, leaseToken, result, null, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (InsightsFailure error)
        {
            var code = PublicError(error.Code);
            if (code == "AI_BUSY" && await jobs.DeferAsync(job.JobId, leaseToken, BusyRetryDelay, BusyMaxWait, ct)) return Unit.Value;
            await FailAsync(job, leaseToken, code, ct);
        }
        catch { await FailAsync(job, leaseToken, "AI_DEPENDENCY_UNAVAILABLE", ct); }
        return Unit.Value;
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
