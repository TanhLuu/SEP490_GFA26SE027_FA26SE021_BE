using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyAudience
{
    public Guid SurveyAudienceId { get; set; }
    public Guid SurveyId { get; set; }
    public SurveyAudienceType AudienceType { get; set; }
    public Guid? AudienceId { get; set; }
}
