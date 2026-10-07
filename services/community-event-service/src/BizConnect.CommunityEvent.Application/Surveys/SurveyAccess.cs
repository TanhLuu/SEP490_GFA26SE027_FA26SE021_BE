using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Application.Surveys;

public sealed class SurveyAccess(ICurrentActor actor, IContentMembershipBoundary membership)
{
    public void EnsureParticipant(Guid tenantId)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null) throw new UnauthenticatedException();
        if (tenantId == Guid.Empty || actor.TenantId != tenantId || actor.CompanyId is null ||
            !(actor.Role == "BUSINESS_OWNER" ||
              (actor.Role is "CUSTOM" or "ASSOCIATION_ADMIN" && actor.Permissions.Contains(CommunityPermissions.SURVEY_RESPOND))))
            throw new ForbiddenException();
    }

    public async Task<ContentReaderContext> ResolveAsync(Guid tenantId, CancellationToken ct)
    {
        EnsureParticipant(tenantId);
        var context = await membership.ResolveReaderAsync(tenantId, actor.AccountId!.Value, actor.CompanyId, ct);
        if (context is null || context.TenantId != tenantId || context.AccountId != actor.AccountId ||
            context.CompanyId != actor.CompanyId || context.MembershipTierIds is null || context.OrganizationUnitIds is null ||
            context.MembershipTierIds.Count > 1000 || context.OrganizationUnitIds.Count > 1000)
            throw new ExternalDependencyUnavailableException();
        if (!context.ActiveMembership || !context.CompanyUsable) throw new ForbiddenException();
        return context;
    }

    public static bool Matches(Survey survey, ContentReaderContext reader) =>
        survey.TenantId == reader.TenantId && reader.CompanyId is not null && reader.CompanyUsable && reader.ActiveMembership &&
        survey.Audiences.Any(a => a.AudienceType switch
        {
            "ALL_MEMBERS" => true,
            "COMPANY" => a.AudienceId == reader.CompanyId,
            "MEMBERSHIP_TIER" => reader.MembershipTierIds.Contains(a.AudienceId!.Value),
            "ORGANIZATION_UNIT" => reader.OrganizationUnitsVerified
                ? reader.OrganizationUnitIds.Contains(a.AudienceId!.Value) : throw new ExternalDependencyUnavailableException(),
            _ => false
        });
}
