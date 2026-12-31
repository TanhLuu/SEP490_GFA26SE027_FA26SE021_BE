using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;

public sealed class QueueEngagementNarrativeCommandHandler(ICurrentActor actor, IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy,
    MemberCareReader care, EngagementNarrativeWakeup? wakeup = null, IEngagementAssessmentFacts? facts = null, IEngagementFlagStore? flags = null,
    EngagementMemberRefresh? refresh = null)
    : IRequestHandler<QueueEngagementNarrativeCommand, EngagementNarrativeJobView>
{
    public async Task<EngagementNarrativeJobView> Handle(QueueEngagementNarrativeCommand request, CancellationToken ct)
    {
        var account = InsightsAuthorization.RequireMemberSupport(actor, request.TenantId);
        ReportingRules.Require(request.TenantId != Guid.Empty && request.CompanyId != Guid.Empty && request.ClientRequestId != Guid.Empty, "INVALID_SUBJECT");
        var financial = actor.Permissions.Contains("INSIGHTS_FINANCIAL_READ");
        MemberAssessmentFacts? snapshot = null;
        if (refresh is not null)
        {
            // "AI phân tích" first brings the member's counts and classification up to date, then writes the text from the
            // same facts. Best effort: when it cannot (source down, never evaluated…), the analysis uses the last classification.
            try { snapshot = (await refresh.RefreshWithFactsAsync(request.TenantId, request.CompanyId, financial, ct)).Current; }
            catch (InsightsFailure) { }
        }
        if (snapshot is null && facts is not null)
            snapshot = await facts.ReadAsync(request.TenantId, request.CompanyId, financial, request.ClientRequestId, ct);
        if (snapshot is not null)
            snapshot = await care.WithCareAsync(snapshot, flags is null ? null : await flags.LatestForAsync(request.TenantId, request.CompanyId, ct), request.ClientRequestId, ct);
        var preparation = snapshot is null ? null : MemberAssessmentContract.Prepare(snapshot);
        var job = await jobs.QueueAsync(request.TenantId, request.CompanyId, account, request.ClientRequestId, ct, preparation);
        if (job.Status == EngagementJobStatus.QUEUED) wakeup?.Notify();
        return await EngagementJobAccess.ProtectAsync(actor, policy, job, ct);
    }
}
