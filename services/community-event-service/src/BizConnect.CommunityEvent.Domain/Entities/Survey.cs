using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class Survey
{
    private readonly List<SurveyAudience> _audiences = [];
    private readonly List<SurveyQuestion> _questions = [];
    private Survey()
    {
    }

    public Guid SurveyId { get; private set; }
    public Guid TenantId { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public SurveyStatus Status { get; private set; } = SurveyStatus.DRAFT;
    public bool AnonymousResponse { get; private set; }
    public DateTimeOffset? OpensAt { get; private set; }
    public DateTimeOffset? ClosesAt { get; private set; }
    public Guid CreatedByAccountId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyCollection<SurveyAudience> Audiences => _audiences.AsReadOnly();
    public IReadOnlyCollection<SurveyQuestion> Questions => _questions.AsReadOnly();

    public static Survey Create(Guid tenantId, Guid creator, string title, string? description, bool anonymous, DateTimeOffset? opensAt, DateTimeOffset? closesAt, IReadOnlyList<SurveyAudienceInput> audiences, IReadOnlyList<SurveyQuestionInput> questions, DateTimeOffset now)
    {
        SurveyRules.Id(tenantId);
        SurveyRules.Id(creator);
        var survey = new Survey
        {
            SurveyId = Guid.NewGuid(),
            TenantId = tenantId,
            CreatedByAccountId = creator,
            CreatedAt = now.ToUniversalTime()
        };
        survey.Update(title, description, anonymous, opensAt, closesAt, audiences, questions);
        return survey;
    }

    public void Update(string title, string? description, bool anonymous, DateTimeOffset? opensAt, DateTimeOffset? closesAt, IReadOnlyList<SurveyAudienceInput> audiences, IReadOnlyList<SurveyQuestionInput> questions)
    {
        if (Status != SurveyStatus.DRAFT)
            throw new SurveyStateException();
        InputValidation.Text(title, 250, "title", required: true);
        InputValidation.Text(description, 10000, "description", multiline: true);
        ArgumentNullException.ThrowIfNull(audiences);
        ArgumentNullException.ThrowIfNull(questions);
        if (audiences.Count > 200 || questions.Count > 100 || opensAt >= closesAt)
            throw new ArgumentException("Invalid survey configuration.");
        var nextAudiences = audiences.Select(x => SurveyAudience.Create(SurveyId, x)).ToArray();
        if (nextAudiences.Select(x => (x.AudienceType, x.AudienceId)).Distinct().Count() != nextAudiences.Length || (nextAudiences.Any(x => x.AudienceType == SurveyAudienceType.ALL_MEMBERS) && nextAudiences.Length != 1))
            throw new ArgumentException("Invalid audience combination.");
        var nextQuestions = questions.Select(x => SurveyQuestion.Create(SurveyId, x)).ToArray();
        Title = title;
        Description = description;
        AnonymousResponse = anonymous;
        OpensAt = opensAt?.ToUniversalTime();
        ClosesAt = closesAt?.ToUniversalTime();
        _audiences.Clear();
        _audiences.AddRange(nextAudiences);
        _questions.Clear();
        _questions.AddRange(nextQuestions);
    }

    public void Open(DateTimeOffset now)
    {
        if (Status != SurveyStatus.DRAFT)
            throw new SurveyStateException();
        if (_audiences.Count == 0 || _questions.Count == 0 || ClosesAt <= now || _questions.Any(q => q.QuestionType is SurveyQuestionType.SINGLE_CHOICE or SurveyQuestionType.MULTIPLE_CHOICE && (q.Options.Count < 2 || q.Options.Select(o => o.OptionText).Distinct(StringComparer.Ordinal).Count() < 2)))
            throw new ArgumentException("Survey is not ready to open.");
        OpensAt ??= now.ToUniversalTime();
        Status = SurveyStatus.OPEN;
    }

    public void Close(DateTimeOffset now)
    {
        if (Status != SurveyStatus.OPEN)
            throw new SurveyStateException();
        Status = SurveyStatus.CLOSED;
        if (ClosesAt is null || ClosesAt > now)
            ClosesAt = now.ToUniversalTime();
    }

    public void Cancel()
    {
        if (Status is not (SurveyStatus.DRAFT or SurveyStatus.OPEN))
            throw new SurveyStateException();
        Status = SurveyStatus.CANCELLED;
    }

    public string DisplayStatus(DateTimeOffset now) => Status != SurveyStatus.OPEN ? Status.ToString() : ClosesAt <= now ? nameof(SurveyStatus.CLOSED) : OpensAt > now ? "SCHEDULED" : nameof(SurveyStatus.OPEN);
    public bool AcceptsResponses(DateTimeOffset now) => Status == SurveyStatus.OPEN && (OpensAt is null || OpensAt <= now) && (ClosesAt is null || now < ClosesAt);
}
