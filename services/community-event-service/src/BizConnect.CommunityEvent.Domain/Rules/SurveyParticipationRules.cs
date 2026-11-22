using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class SurveyParticipationRules
{
    public static SurveyParticipation Record(Guid surveyId, Guid companyId)
    {
        SurveyRules.Id(surveyId);
        SurveyRules.Id(companyId);
        return new()
        {
            SurveyId = surveyId,
            CompanyId = companyId
        };
    }
}
