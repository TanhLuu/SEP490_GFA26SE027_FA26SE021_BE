using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSettings;

/// <summary>Data sharing and sensitivity are the association's decision: its administrator only, not delegated staff.</summary>
public sealed class UpdateEngagementSettingsCommandHandler(ICurrentActor actor, IEngagementTenantSettingsStore store, TimeProvider clock)
    : IRequestHandler<UpdateEngagementSettingsCommand, EngagementTenantSettingsView>
{
    public async Task<EngagementTenantSettingsView> Handle(UpdateEngagementSettingsCommand request, CancellationToken ct)
    {
        var account = InsightsAuthorization.RequireMemberSupport(actor, request.TenantId);
        ReportingRules.Require(actor.Role == "ASSOCIATION_ADMIN", "FORBIDDEN", InsightsFailureKind.Forbidden);
        var stored = await store.FindAsync(request.TenantId, ct);
        var settings = stored ?? EngagementTenantRules.Default(request.TenantId);
        var change = request.Change;
        EngagementTenantRules.Change(settings, change.ShareForTraining, change.Threshold is { } t ? (decimal)t : null, change.Version, account, clock.GetUtcNow());
        await store.SaveAsync(settings, stored is null, ct);
        return EngagementSettings.View(settings);
    }
}
