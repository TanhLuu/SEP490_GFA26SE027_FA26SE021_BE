using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyAnswerOption
{
    private SurveyAnswerOption()
    {
    }

    internal SurveyAnswerOption(Guid answerId, Guid optionId)
    {
        AnswerId = answerId;
        OptionId = optionId;
    }

    public Guid AnswerId { get; private set; }
    public Guid OptionId { get; private set; }
}
