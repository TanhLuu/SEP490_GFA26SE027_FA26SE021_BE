namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyAnswer
{
    internal readonly List<SurveyAnswerOption> _options = [];
    public Guid AnswerId { get; set; }
    public Guid ResponseId { get; set; }
    public Guid QuestionId { get; set; }
    public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public IReadOnlyCollection<SurveyAnswerOption> Options => _options.AsReadOnly();
}
