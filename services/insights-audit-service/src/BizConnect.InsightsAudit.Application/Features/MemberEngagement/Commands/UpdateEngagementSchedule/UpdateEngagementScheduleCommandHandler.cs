using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSchedule;

public sealed class UpdateEngagementScheduleCommandHandler(ICurrentActor actor, IEngagementScheduleStore store, TimeProvider clock)
    : IRequestHandler<UpdateEngagementScheduleCommand, EngagementScheduleView>
{
    public async Task<EngagementScheduleView> Handle(UpdateEngagementScheduleCommand request, CancellationToken ct)
    {
        var account = InsightsAuthorization.RequireSuperAdmin(actor);
        var settings = await store.GetAsync(ct);
        var now = clock.GetUtcNow();
        var change = request.Change;
        EngagementScheduleRules.Change(settings, change.Enabled, change.IntervalHours, change.RunAtHour, change.Version, account, now);
        await store.SaveAsync(settings, ct);
        return EngagementScheduleView.From(settings, now);
    }
}
