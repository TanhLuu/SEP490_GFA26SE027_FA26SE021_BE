namespace BizConnect.CommunityEvent.Domain.Surveys;

public sealed class SurveyStateException : Exception;
public sealed record SurveyAudienceInput([property: System.Text.Json.Serialization.JsonRequired] SurveyAudienceType AudienceType, Guid? AudienceId = null);
public sealed record SurveyOptionInput(string OptionText, int SortOrder = 0);
public sealed record SurveyQuestionInput(string QuestionText, [property: System.Text.Json.Serialization.JsonRequired] SurveyQuestionType QuestionType, bool IsRequired,
    int SortOrder = 0, IReadOnlyList<SurveyOptionInput>? Options = null);

internal static class SurveyRules
{
    public static void Id(Guid id)
    {
        if (id == Guid.Empty) throw new ArgumentException("Invalid identifier.");
    }
    public static string Text(string? text, int limit)
    {
        InputValidation.Text(text, limit, "questions", required: true, multiline: true);
        return text!.Trim();
    }
}

public sealed class SurveyAudience
{
    private SurveyAudience() { }
    public Guid SurveyAudienceId { get; private set; }
    public Guid SurveyId { get; private set; }
    public SurveyAudienceType AudienceType { get; private set; }
    public Guid? AudienceId { get; private set; }
    public static SurveyAudience Create(Guid surveyId, SurveyAudienceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        SurveyRules.Id(surveyId);
        if (input.AudienceType is not (SurveyAudienceType.ALL_MEMBERS or SurveyAudienceType.MEMBERSHIP_PACKAGE) ||
            (input.AudienceType == SurveyAudienceType.ALL_MEMBERS ? input.AudienceId is not null : input.AudienceId is null || input.AudienceId == Guid.Empty))
            throw new ArgumentException("Invalid survey audience.");
        return new()
        {
            SurveyAudienceId = Guid.NewGuid(),
            SurveyId = surveyId,
            AudienceType = input.AudienceType,
            AudienceId = input.AudienceId
        };
    }
}

public sealed class SurveyQuestion
{
    private readonly List<SurveyOption> _options = [];
    private SurveyQuestion() { }
    public Guid QuestionId { get; private set; }
    public Guid SurveyId { get; private set; }
    public string QuestionText { get; private set; } = null!;
    public SurveyQuestionType QuestionType { get; private set; }
    public bool IsRequired { get; private set; }
    public int SortOrder { get; private set; }
    public IReadOnlyCollection<SurveyOption> Options => _options.AsReadOnly();
    public static SurveyQuestion Create(Guid surveyId, SurveyQuestionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        SurveyRules.Id(surveyId);
        if (input.QuestionType is not (SurveyQuestionType.SINGLE_CHOICE or SurveyQuestionType.MULTIPLE_CHOICE or SurveyQuestionType.TEXT or SurveyQuestionType.RATING or SurveyQuestionType.NUMBER) ||
            input.SortOrder < 0 || input.Options?.Count > 100 ||
            (input.QuestionType is SurveyQuestionType.TEXT or SurveyQuestionType.RATING or SurveyQuestionType.NUMBER && input.Options?.Count > 0))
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
        question._options.AddRange((input.Options ?? []).Select(x => SurveyOption.Create(question.QuestionId, x)));
        InputValidation.Require(question._options.Select(o => o.OptionText).Distinct(StringComparer.OrdinalIgnoreCase).Count() == question._options.Count,
            "SURVEY_OPTIONS_DUPLICATE", "questions");
        return question;
    }
}

public sealed class SurveyOption
{
    private SurveyOption() { }
    public Guid OptionId { get; private set; }
    public Guid QuestionId { get; private set; }
    public string OptionText { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public static SurveyOption Create(Guid questionId, SurveyOptionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        SurveyRules.Id(questionId);
        if (input.SortOrder < 0) throw new ArgumentException("Invalid sort order.");
        return new()
        {
            OptionId = Guid.NewGuid(),
            QuestionId = questionId,
            OptionText = SurveyRules.Text(input.OptionText, 500),
            SortOrder = input.SortOrder
        };
    }
}
