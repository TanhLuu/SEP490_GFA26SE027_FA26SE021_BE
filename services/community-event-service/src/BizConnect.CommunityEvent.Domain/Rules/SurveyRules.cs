using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class SurveyRules
{
    internal static void Id(Guid id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Invalid identifier.");
    }

    internal static string Text(string? text, int limit)
    {
        InputValidation.Text(text, limit, "questions", required: true, multiline: true);
        return text!.Trim();
    }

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
        SurveyRules.Update(survey, title, description, anonymous, opensAt, closesAt, audiences, questions);
        return survey;
    }

    public static void Update(Survey entity, string title, string? description, bool anonymous, DateTimeOffset? opensAt, DateTimeOffset? closesAt, IReadOnlyList<SurveyAudienceInput> audiences, IReadOnlyList<SurveyQuestionInput> questions)
    {
        if (entity.Status != SurveyStatus.DRAFT)
            throw new SurveyStateException();
        InputValidation.Text(title, 250, "title", required: true);
        InputValidation.Text(description, 10000, "description", multiline: true);
        ArgumentNullException.ThrowIfNull(audiences);
        ArgumentNullException.ThrowIfNull(questions);
        if (audiences.Count > 200 || questions.Count > 100 || opensAt >= closesAt)
            throw new ArgumentException("Invalid survey configuration.");
        var nextAudiences = audiences.Select(x => SurveyAudienceRules.Create(entity.SurveyId, x)).ToArray();
        if (nextAudiences.Select(x => (x.AudienceType, x.AudienceId)).Distinct().Count() != nextAudiences.Length || (nextAudiences.Any(x => x.AudienceType == SurveyAudienceType.ALL_MEMBERS) && nextAudiences.Length != 1))
            throw new ArgumentException("Invalid audience combination.");
        var nextQuestions = questions.Select(x => SurveyQuestionRules.Create(entity.SurveyId, x)).ToArray();
        entity.Title = title;
        entity.Description = description;
        entity.AnonymousResponse = anonymous;
        entity.OpensAt = opensAt?.ToUniversalTime();
        entity.ClosesAt = closesAt?.ToUniversalTime();
        entity._audiences.Clear();
        entity._audiences.AddRange(nextAudiences);
        entity._questions.Clear();
        entity._questions.AddRange(nextQuestions);
    }

    public static void Open(Survey entity, DateTimeOffset now)
    {
        if (entity.Status != SurveyStatus.DRAFT)
            throw new SurveyStateException();
        if (entity._audiences.Count == 0 || entity._questions.Count == 0 || entity.ClosesAt <= now || entity._questions.Any(q => q.QuestionType is SurveyQuestionType.SINGLE_CHOICE or SurveyQuestionType.MULTIPLE_CHOICE && (q.Options.Count < 2 || q.Options.Select(o => o.OptionText).Distinct(StringComparer.Ordinal).Count() < 2)))
            throw new ArgumentException("Survey is not ready to open.");
        entity.OpensAt ??= now.ToUniversalTime();
        entity.Status = SurveyStatus.OPEN;
    }

    public static void Close(Survey entity, DateTimeOffset now)
    {
        if (entity.Status != SurveyStatus.OPEN)
            throw new SurveyStateException();
        entity.Status = SurveyStatus.CLOSED;
        if (entity.ClosesAt is null || entity.ClosesAt > now)
            entity.ClosesAt = now.ToUniversalTime();
    }

    public static void Cancel(Survey entity)
    {
        if (entity.Status is not (SurveyStatus.DRAFT or SurveyStatus.OPEN))
            throw new SurveyStateException();
        entity.Status = SurveyStatus.CANCELLED;
    }

    public static string DisplayStatus(Survey entity, DateTimeOffset now) => entity.Status != SurveyStatus.OPEN ? entity.Status.ToString() : entity.ClosesAt <= now ? nameof(SurveyStatus.CLOSED) : entity.OpensAt > now ? "SCHEDULED" : nameof(SurveyStatus.OPEN);
    public static bool AcceptsResponses(Survey entity, DateTimeOffset now) => entity.Status == SurveyStatus.OPEN && (entity.OpensAt is null || entity.OpensAt <= now) && (entity.ClosesAt is null || now < entity.ClosesAt);
}
