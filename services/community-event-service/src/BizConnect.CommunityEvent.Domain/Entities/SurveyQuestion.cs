using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyQuestion
{
    internal readonly List<SurveyOption> _options = [];
    public Guid QuestionId { get; set; }
    public Guid SurveyId { get; set; }
    public string QuestionText { get; set; } = null!;
    public SurveyQuestionType QuestionType { get; set; }
    public bool IsRequired { get; set; }
    public int SortOrder { get; set; }
    public IReadOnlyCollection<SurveyOption> Options => _options.AsReadOnly();
}
