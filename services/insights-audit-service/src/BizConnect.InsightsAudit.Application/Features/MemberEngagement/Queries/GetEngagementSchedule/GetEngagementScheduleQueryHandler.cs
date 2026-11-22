using BizConnect.InsightsAudit.Application.Common;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSchedule;

public sealed class GetEngagementScheduleQueryHandler(ICurrentActor actor, IEngagementScheduleStore store, TimeProvider clock)
    : IRequestHandler<GetEngagementScheduleQuery, EngagementScheduleView>
{
    public async Task<EngagementScheduleView> Handle(GetEngagementScheduleQuery request, CancellationToken ct)
    {
        InsightsAuthorization.RequireSuperAdmin(actor);
        return EngagementScheduleView.From(await store.GetAsync(ct), clock.GetUtcNow());
    }
}
