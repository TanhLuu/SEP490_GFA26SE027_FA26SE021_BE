namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyOption
{
    public Guid OptionId { get; set; }
    public Guid QuestionId { get; set; }
    public string OptionText { get; set; } = null!;
    public int SortOrder { get; set; }
}
