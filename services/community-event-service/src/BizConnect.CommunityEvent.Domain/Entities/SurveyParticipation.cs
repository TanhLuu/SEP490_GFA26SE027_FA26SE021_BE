using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.Surveys;
// Participation is separate from answers: no response id, account id or timestamp links anonymous content.
public sealed class SurveyParticipation
{
    private SurveyParticipation()
    {
    }

    public Guid SurveyId { get; private set; }
    public Guid CompanyId { get; private set; }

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
