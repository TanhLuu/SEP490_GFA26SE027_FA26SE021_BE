using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;

public sealed class QueueEngagementNarrativeCommandHandler(ICurrentActor actor, IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy,
    EngagementNarrativeWakeup? wakeup = null, IEngagementAssessmentFacts? facts = null)
    : IRequestHandler<QueueEngagementNarrativeCommand, EngagementNarrativeJobView>
{
    public async Task<EngagementNarrativeJobView> Handle(QueueEngagementNarrativeCommand request, CancellationToken ct)
    {
        var account = InsightsAuthorization.RequireMemberSupport(actor, request.TenantId);
        ReportingRules.Require(request.TenantId != Guid.Empty && request.CompanyId != Guid.Empty && request.ClientRequestId != Guid.Empty, "INVALID_SUBJECT");
        var financial = actor.Permissions.Contains("INSIGHTS_FINANCIAL_READ");
        var snapshot = facts is null ? null : await facts.ReadAsync(request.TenantId, request.CompanyId, financial, request.ClientRequestId, ct);
        var preparation = snapshot is null ? null : MemberAssessmentContract.Prepare(snapshot);
        var job = await jobs.QueueAsync(request.TenantId, request.CompanyId, account, request.ClientRequestId, ct, preparation);
        if (job.Status == EngagementJobStatus.QUEUED) wakeup?.Notify();
        return await EngagementJobAccess.ProtectAsync(actor, policy, job, ct);
    }
}
