namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyAnswerOption
{
    public SurveyAnswerOption(Guid answerId, Guid optionId)
    {
        AnswerId = answerId;
        OptionId = optionId;
    }

    public Guid AnswerId { get; set; }
    public Guid OptionId { get; set; }
}
