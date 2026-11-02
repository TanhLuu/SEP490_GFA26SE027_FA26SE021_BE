using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Application.Features.Surveys;
public static class SurveyRules
{
    public static void EnsureParticipant(ICurrentActor actor, Guid tenantId)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new UnauthenticatedException();
        if (tenantId == Guid.Empty || actor.TenantId != tenantId || actor.CompanyId is null || !(actor.Role == "BUSINESS_OWNER" || (actor.Role is "CUSTOM" or "ASSOCIATION_ADMIN" && actor.Permissions.Contains(CommunityPermissions.SURVEY_RESPOND))))
            throw new ForbiddenException();
    }

    public static bool Matches(Survey survey, ContentReaderContext reader) => survey.TenantId == reader.TenantId && reader.CompanyId is not null && reader.CompanyUsable && reader.ActiveMembership && survey.Audiences.Any(a => a.AudienceType switch
    {
        SurveyAudienceType.ALL_MEMBERS => true,
        SurveyAudienceType.MEMBERSHIP_PACKAGE => reader.MembershipPackageIds.Contains(a.AudienceId!.Value),
        _ => false
    });
    public static BizConnect.CommunityEvent.Domain.Integration.OutboxMessage OpenedMessage(BizConnect.CommunityEvent.Domain.Surveys.Survey survey, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return BizConnect.CommunityEvent.Domain.Integration.OutboxMessage.CreatePending(new(id, "CommunitySurveyOpened", 1, System.Text.Json.JsonSerializer.Serialize(new { surveyId = survey.SurveyId, tenantId = survey.TenantId, page = 1, originalEventId = id }), now, "Survey", survey.SurveyId));
    }
}
