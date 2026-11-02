using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyAudience
{
    private SurveyAudience()
    {
    }

    public Guid SurveyAudienceId { get; private set; }
    public Guid SurveyId { get; private set; }
    public SurveyAudienceType AudienceType { get; private set; }
    public Guid? AudienceId { get; private set; }

    public static SurveyAudience Create(Guid surveyId, SurveyAudienceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        SurveyRules.Id(surveyId);
        if (input.AudienceType is not (SurveyAudienceType.ALL_MEMBERS or SurveyAudienceType.MEMBERSHIP_PACKAGE) || (input.AudienceType == SurveyAudienceType.ALL_MEMBERS ? input.AudienceId is not null : input.AudienceId is null || input.AudienceId == Guid.Empty))
            throw new ArgumentException("Invalid survey audience.");
        return new()
        {
            SurveyAudienceId = Guid.NewGuid(),
            SurveyId = surveyId,
            AudienceType = input.AudienceType,
            AudienceId = input.AudienceId
        };
    }
}
