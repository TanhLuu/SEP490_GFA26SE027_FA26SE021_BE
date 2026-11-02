using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyOption
{
    private SurveyOption()
    {
    }

    public Guid OptionId { get; private set; }
    public Guid QuestionId { get; private set; }
    public string OptionText { get; private set; } = null!;
    public int SortOrder { get; private set; }

    public static SurveyOption Create(Guid questionId, SurveyOptionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        SurveyRules.Id(questionId);
        if (input.SortOrder < 0)
            throw new ArgumentException("Invalid sort order.");
        return new()
        {
            OptionId = Guid.NewGuid(),
            QuestionId = questionId,
            OptionText = SurveyRules.Text(input.OptionText, 500),
            SortOrder = input.SortOrder
        };
    }
}
