using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class SurveyOptionRules
{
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
