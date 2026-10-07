using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Application.Surveys;

public sealed class SurveyAudienceValidation(IContentMembershipBoundary membership)
{
    public async Task ValidateAsync(Survey survey, CancellationToken ct)
    {
        foreach (var target in survey.Audiences.Where(a => a.AudienceType != "ALL_MEMBERS"))
            if (!await membership.ValidateAudienceAsync(survey.TenantId, new AudienceTarget(target.AudienceType, target.AudienceId!.Value), ct))
                throw new ArgumentException("Invalid survey audience.");
    }
}
