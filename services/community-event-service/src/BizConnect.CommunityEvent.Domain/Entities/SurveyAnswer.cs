using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyAnswer
{
    private readonly List<SurveyAnswerOption> _options = [];
    private SurveyAnswer()
    {
    }

    public Guid AnswerId { get; private set; }
    public Guid ResponseId { get; private set; }
    public Guid QuestionId { get; private set; }
    public string? TextValue { get; private set; }
    public decimal? NumberValue { get; private set; }
    public IReadOnlyCollection<SurveyAnswerOption> Options => _options.AsReadOnly();

    internal static SurveyAnswer Create(Guid responseId, SurveyQuestion question, SurveyAnswerInput input)
    {
        var options = input.OptionIds ?? [];
        var valid = question.QuestionType switch
        {
            SurveyQuestionType.TEXT => !string.IsNullOrWhiteSpace(input.TextValue) && input.TextValue.Length <= 10000 && input.NumberValue is null && options.Count == 0,
            SurveyQuestionType.RATING => input.NumberValue is >= 1 and <= 5 && input.TextValue is null && options.Count == 0 && decimal.Truncate(input.NumberValue.Value) == input.NumberValue.Value,
            SurveyQuestionType.NUMBER => input.NumberValue is not null && input.TextValue is null && options.Count == 0 && input.NumberValue.Value >= -9999999999999999.9999m && input.NumberValue.Value <= 9999999999999999.9999m && decimal.Round(input.NumberValue.Value, 4) == input.NumberValue.Value,
            SurveyQuestionType.SINGLE_CHOICE => input.TextValue is null && input.NumberValue is null && options.Count == 1,
            SurveyQuestionType.MULTIPLE_CHOICE => input.TextValue is null && input.NumberValue is null && options.Count > 0,
            _ => false
        };
        if (!valid || options.Distinct().Count() != options.Count || options.Any(id => !question.Options.Any(o => o.OptionId == id)))
            throw new ArgumentException("Invalid response answers.");
        var answer = new SurveyAnswer
        {
            AnswerId = Guid.NewGuid(),
            ResponseId = responseId,
            QuestionId = question.QuestionId,
            TextValue = input.TextValue,
            NumberValue = input.NumberValue
        };
        answer._options.AddRange(options.Select(id => new SurveyAnswerOption(answer.AnswerId, id)));
        return answer;
    }
}
