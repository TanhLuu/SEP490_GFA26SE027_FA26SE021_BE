using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

public static class EngagementJobAccess
{
    /// <summary>Hides a financial result from a reader without finance permission and rechecks the package for a finished result.</summary>
    public static async Task<EngagementNarrativeJobView> ProtectAsync(ICurrentActor actor, IInsightsPackagePolicy policy,
        EngagementNarrativeJobView job, CancellationToken ct)
    {
        ReportingRules.Require(!job.RequiresFinancialRead || actor.Permissions.Contains("INSIGHTS_FINANCIAL_READ"), "FORBIDDEN", InsightsFailureKind.Forbidden);
        // Queued status is local and fast. A completed result must still be covered by the current subscription.
        if (job.Status == EngagementJobStatus.SUCCEEDED)
        {
            await policy.RequireAsync(job.TenantId, "ADVANCED_ANALYTICS", ct);
        }
        return job;
    }
}
