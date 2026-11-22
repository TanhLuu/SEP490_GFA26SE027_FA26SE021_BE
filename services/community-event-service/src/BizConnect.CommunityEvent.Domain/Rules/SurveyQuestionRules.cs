using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class SurveyQuestionRules
{
    public static SurveyQuestion Create(Guid surveyId, SurveyQuestionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        SurveyRules.Id(surveyId);
        if (input.QuestionType is not (SurveyQuestionType.SINGLE_CHOICE or SurveyQuestionType.MULTIPLE_CHOICE or SurveyQuestionType.TEXT or SurveyQuestionType.RATING or SurveyQuestionType.NUMBER) || input.SortOrder < 0 || input.Options?.Count > 100 || (input.QuestionType is SurveyQuestionType.TEXT or SurveyQuestionType.RATING or SurveyQuestionType.NUMBER && input.Options?.Count > 0))
            throw new ArgumentException("Invalid questionnaire.");
        var question = new SurveyQuestion
        {
            QuestionId = Guid.NewGuid(),
            SurveyId = surveyId,
            QuestionText = SurveyRules.Text(input.QuestionText, 5000),
            QuestionType = input.QuestionType,
            IsRequired = input.IsRequired,
            SortOrder = input.SortOrder
        };
        question._options.AddRange((input.Options ?? []).Select(x => SurveyOptionRules.Create(question.QuestionId, x)));
        InputValidation.Require(question._options.Select(o => o.OptionText).Distinct(StringComparer.OrdinalIgnoreCase).Count() == question._options.Count, "SURVEY_OPTIONS_DUPLICATE", "questions");
        return question;
    }
}
