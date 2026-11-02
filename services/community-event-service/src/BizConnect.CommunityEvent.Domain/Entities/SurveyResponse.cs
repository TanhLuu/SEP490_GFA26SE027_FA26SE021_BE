using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class SurveyResponse
{
    private readonly List<SurveyAnswer> _answers = [];
    private SurveyResponse()
    {
    }

    public Guid ResponseId { get; private set; }
    public Guid SurveyId { get; private set; }
    public Guid? AccountId { get; private set; }
    public Guid? CompanyId { get; private set; }
    public DateTimeOffset SubmittedAt { get; private set; }
    public IReadOnlyCollection<SurveyAnswer> Answers => _answers.AsReadOnly();

    public static SurveyResponse Submit(Survey survey, Guid accountId, Guid companyId, IReadOnlyList<SurveyAnswerInput> answers, DateTimeOffset now)
    {
        if (!survey.AcceptsResponses(now))
            throw new SurveyStateException();
        SurveyRules.Id(accountId);
        SurveyRules.Id(companyId);
        ArgumentNullException.ThrowIfNull(answers);
        if (answers.Count > survey.Questions.Count || answers.Any(a => a is null) || answers.Select(a => a.QuestionId).Distinct().Count() != answers.Count || survey.Questions.Any(q => q.IsRequired && !answers.Any(a => a.QuestionId == q.QuestionId)))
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
            var question = survey.Questions.SingleOrDefault(q => q.QuestionId == input.QuestionId) ?? throw new ArgumentException("Invalid response answers.");
            response._answers.Add(SurveyAnswer.Create(response.ResponseId, question, input));
        }

        return response;
    }
}
