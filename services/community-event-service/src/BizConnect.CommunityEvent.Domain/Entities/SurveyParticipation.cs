namespace BizConnect.CommunityEvent.Domain.Surveys;
// Participation is separate from answers: no response id, account id or timestamp links anonymous content.
public sealed class SurveyParticipation
{
    public Guid SurveyId { get; set; }
    public Guid CompanyId { get; set; }
}
