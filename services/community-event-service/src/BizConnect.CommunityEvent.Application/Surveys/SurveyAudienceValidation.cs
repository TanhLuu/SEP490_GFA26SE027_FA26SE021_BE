using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Application.Surveys;

public sealed class SurveyAudienceValidation(IContentMembershipBoundary membership)
{
    public async Task ValidateAsync(Survey survey, CancellationToken ct)
    {
        var targets = survey.Audiences.Where(a => a.AudienceType != SurveyAudienceType.ALL_MEMBERS).Select(a => new AudienceTarget(a.AudienceType.ToString(), a.AudienceId!.Value)).ToArray();
        if (!await membership.ValidateAudiencesAsync(survey.TenantId, targets, ct)) throw new ArgumentException("Audience is not valid for this tenant.");
    }
}
