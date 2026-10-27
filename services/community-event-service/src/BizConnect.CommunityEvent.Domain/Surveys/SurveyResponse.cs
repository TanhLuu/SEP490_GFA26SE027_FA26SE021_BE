namespace BizConnect.CommunityEvent.Domain.Surveys;

public sealed record SurveyAnswerInput(Guid QuestionId, string? TextValue = null, decimal? NumberValue = null,
    IReadOnlyList<Guid>? OptionIds = null);

public sealed class SurveyResponse
{
    private readonly List<SurveyAnswer> _answers = [];
    private SurveyResponse() { }
    public Guid ResponseId { get; private set; }
    public Guid SurveyId { get; private set; }
    public Guid? AccountId { get; private set; }
    public Guid? CompanyId { get; private set; }
    public DateTimeOffset SubmittedAt { get; private set; }
    public IReadOnlyCollection<SurveyAnswer> Answers => _answers.AsReadOnly();

    public static SurveyResponse Submit(Survey survey, Guid accountId, Guid companyId,
        IReadOnlyList<SurveyAnswerInput> answers, DateTimeOffset now)
    {
        if (!survey.AcceptsResponses(now)) throw new SurveyStateException();
        SurveyRules.Id(accountId);
        SurveyRules.Id(companyId);
        ArgumentNullException.ThrowIfNull(answers);
        if (answers.Count > survey.Questions.Count || answers.Any(a => a is null) ||
            answers.Select(a => a.QuestionId).Distinct().Count() != answers.Count ||
            survey.Questions.Any(q => q.IsRequired && !answers.Any(a => a.QuestionId == q.QuestionId)))
            throw new ArgumentException("Invalid response answers.");
        var response = new SurveyResponse
        {
            ResponseId = Guid.NewGuid(),
            SurveyId = survey.SurveyId,
            AccountId = survey.AnonymousResponse ? null : accountId,
            CompanyId = survey.AnonymousResponse ? null : companyId,
            SubmittedAt = now.ToUniversalTime()
        };
        foreach (var input in answers)
        {
            var question = survey.Questions.SingleOrDefault(q => q.QuestionId == input.QuestionId)
                ?? throw new ArgumentException("Invalid response answers.");
            response._answers.Add(SurveyAnswer.Create(response.ResponseId, question, input));
        }
        return response;
    }
}

public sealed class SurveyAnswer
{
    private readonly List<SurveyAnswerOption> _options = [];
    private SurveyAnswer() { }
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
            SurveyQuestionType.TEXT => !string.IsNullOrWhiteSpace(input.TextValue) && input.TextValue.Length <= 10000 &&
                input.NumberValue is null && options.Count == 0,
            SurveyQuestionType.RATING => input.NumberValue is >= 1 and <= 5 && input.TextValue is null && options.Count == 0 &&
                decimal.Truncate(input.NumberValue.Value) == input.NumberValue.Value,
            SurveyQuestionType.NUMBER => input.NumberValue is not null && input.TextValue is null && options.Count == 0 &&
                input.NumberValue.Value >= -9999999999999999.9999m && input.NumberValue.Value <= 9999999999999999.9999m &&
                decimal.Round(input.NumberValue.Value, 4) == input.NumberValue.Value,
            SurveyQuestionType.SINGLE_CHOICE => input.TextValue is null && input.NumberValue is null && options.Count == 1,
            SurveyQuestionType.MULTIPLE_CHOICE => input.TextValue is null && input.NumberValue is null && options.Count > 0,
            _ => false
        };
        if (!valid || options.Distinct().Count() != options.Count ||
            options.Any(id => !question.Options.Any(o => o.OptionId == id)))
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

public sealed class SurveyAnswerOption
{
    private SurveyAnswerOption() { }
    internal SurveyAnswerOption(Guid answerId, Guid optionId) { AnswerId = answerId; OptionId = optionId; }
    public Guid AnswerId { get; private set; }
    public Guid OptionId { get; private set; }
}
