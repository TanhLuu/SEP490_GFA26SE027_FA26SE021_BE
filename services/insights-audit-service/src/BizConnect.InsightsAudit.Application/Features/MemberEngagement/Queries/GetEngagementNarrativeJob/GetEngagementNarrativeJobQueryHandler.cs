using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;

public sealed class GetEngagementNarrativeJobQueryHandler(ICurrentActor actor, IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy)
    : IRequestHandler<GetEngagementNarrativeJobQuery, EngagementNarrativeJobView>
{
    public async Task<EngagementNarrativeJobView> Handle(GetEngagementNarrativeJobQuery request, CancellationToken ct)
    {
        var account = InsightsAuthorization.RequireMemberSupport(actor, request.TenantId);
        var job = await jobs.GetAsync(request.TenantId, account, request.JobId, ct) ?? throw new InsightsFailure(InsightsFailureKind.NotFound, "AI_ANALYSIS_JOB_NOT_FOUND");
        return await EngagementJobAccess.ProtectAsync(actor, policy, job, ct);
    }
}
