using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSettings;

public sealed class GetEngagementSettingsQueryHandler(ICurrentActor actor, IEngagementTenantSettingsStore store)
    : IRequestHandler<GetEngagementSettingsQuery, EngagementTenantSettingsView>
{
    public async Task<EngagementTenantSettingsView> Handle(GetEngagementSettingsQuery request, CancellationToken ct)
    {
        InsightsAuthorization.RequireMemberSupport(actor, request.TenantId);
        var settings = await store.FindAsync(request.TenantId, ct) ?? EngagementTenantRules.Default(request.TenantId);
        return EngagementSettings.View(settings);
    }
}
