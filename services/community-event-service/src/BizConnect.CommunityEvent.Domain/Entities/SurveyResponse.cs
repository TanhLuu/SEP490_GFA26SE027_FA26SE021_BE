namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyResponse
{
    internal readonly List<SurveyAnswer> _answers = [];
    public Guid ResponseId { get; set; }
    public Guid SurveyId { get; set; }
    public Guid? AccountId { get; set; }
    public Guid? CompanyId { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public IReadOnlyCollection<SurveyAnswer> Answers => _answers.AsReadOnly();
}
