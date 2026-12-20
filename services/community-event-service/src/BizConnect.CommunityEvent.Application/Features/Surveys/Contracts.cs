using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Application.Features.Surveys;

public static class SurveyCodes
{
    public const string RoleNotAllowed = "SURVEY_ROLE_NOT_ALLOWED";
    public const string CompanyUnavailable = "SURVEY_COMPANY_UNAVAILABLE";
    public const string MembershipRequired = "SURVEY_MEMBERSHIP_REQUIRED";
    public const string NotInAudience = "SURVEY_NOT_IN_AUDIENCE";
    public const string AnonymousResponses = "SURVEY_ANONYMOUS_RESPONSES";
}
public sealed record SurveyWriteRequest(string Title, string? Description = null, bool AnonymousResponse = false, DateTimeOffset? OpensAt = null, DateTimeOffset? ClosesAt = null, IReadOnlyList<SurveyAudienceInput>? Audiences = null, IReadOnlyList<SurveyQuestionInput>? Questions = null);
public sealed record SurveySubmitRequest(IReadOnlyList<SurveyAnswerInput> Answers);
public sealed record SurveyOptionDto(Guid OptionId, string OptionText, int SortOrder);
public sealed record SurveyQuestionDto(Guid QuestionId, string QuestionText, SurveyQuestionType QuestionType, bool IsRequired, int SortOrder, IReadOnlyList<SurveyOptionDto> Options);
public sealed record SurveyDto(Guid SurveyId, Guid TenantId, string Title, string? Description, string Status, bool AnonymousResponse, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, Guid CreatedByAccountId, DateTimeOffset CreatedAt, IReadOnlyList<SurveyAudienceInput> Audiences, IReadOnlyList<SurveyQuestionDto> Questions, string? CancellationReason = null)
{
    public static IReadOnlyList<SurveyQuestionDto> Questionnaire(Survey survey) => survey.Questions.OrderBy(q => q.SortOrder).ThenBy(q => q.QuestionId).Select(q => new SurveyQuestionDto(q.QuestionId, q.QuestionText, q.QuestionType, q.IsRequired, q.SortOrder, q.Options.OrderBy(o => o.SortOrder).ThenBy(o => o.OptionId).Select(o => new SurveyOptionDto(o.OptionId, o.OptionText, o.SortOrder)).ToArray())).ToArray();
    public static SurveyDto From(Survey survey, DateTimeOffset? now = null) => new(survey.SurveyId, survey.TenantId, survey.Title, survey.Description, SurveyRules.DisplayStatus(survey, now ?? DateTimeOffset.UtcNow), survey.AnonymousResponse, survey.OpensAt, survey.ClosesAt, survey.CreatedByAccountId, survey.CreatedAt, survey.Audiences.Select(a => new SurveyAudienceInput(a.AudienceType, a.AudienceId)).ToArray(), Questionnaire(survey), survey.CancellationReason);
}

/// <summary>Status is the display status (OPEN, CLOSED, CANCELLED…). After submitting a survey that is not anonymous, Questions and MyAnswers return the company's own answers read-only; an anonymous response is never linked back to the company.</summary>
public sealed record SurveyParticipationDto(Guid SurveyId, string Title, string? Description, bool AnonymousResponse, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, IReadOnlyList<SurveyQuestionDto> Questions, bool AlreadySubmitted = false, string Status = "OPEN", DateTimeOffset? SubmittedAt = null, IReadOnlyList<SurveyOwnAnswerDto>? MyAnswers = null, string? CancellationReason = null);
public sealed record SurveyOwnAnswerDto(Guid QuestionId, string? TextValue, decimal? NumberValue, IReadOnlyList<Guid> OptionIds);
public sealed record SurveyOwnResponse(DateTimeOffset SubmittedAt, IReadOnlyList<SurveyOwnAnswerDto> Answers);
public sealed record SurveySummary(Guid SurveyId, Guid TenantId, string Title, string Status, bool AnonymousResponse, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, DateTimeOffset CreatedAt, bool AlreadySubmitted = false, int QuestionCount = 0);
public sealed record SurveySubmissionReceipt(Guid? ResponseId, DateTimeOffset? SubmittedAt, bool AlreadySubmitted = false);
public sealed record SurveyOptionResult(Guid OptionId, string OptionText, long Count, decimal? Percentage);
public sealed record SurveyQuestionResult(Guid QuestionId, string QuestionText, SurveyQuestionType QuestionType, long AnsweredCount, long NumericCount, double? Average, IReadOnlyList<SurveyOptionResult> Options);
public sealed record SurveyResults(Guid SurveyId, long TotalResponses, IReadOnlyList<SurveyQuestionResult> Questions, long? ParticipatingCompanies = null, long? EligibleCompanies = null, long? EligibleParticipatingCompanies = null, decimal? ParticipationRate = null);
public sealed record SurveyTextAnswer(string Text);
public sealed record SurveyResponseDetail(Guid ResponseId, Guid? AccountId, Guid? CompanyId, DateTimeOffset SubmittedAt,
    IReadOnlyList<SurveyOwnAnswerDto> Answers, string? CompanyName = null, string? AccountName = null);
public interface ISurveyAudienceDirectory
{
    Task<IReadOnlyList<Guid>> CompaniesAsync(Survey survey, CancellationToken ct);
}

public interface ISurveyStore
{
    Task CreateAsync(Survey survey, CancellationToken ct);
    // Detached snapshot: handlers can preflight domain validation before external calls.
    // Mutations must reload/recheck the authoritative aggregate under WithLockedAsync.
    Task<Survey?> FindAsync(Guid tenantId, Guid surveyId, CancellationToken ct);
    // Holds the root row lock through validation, mutations, SaveChanges and commit.
    Task<T> WithLockedAsync<T>(Guid tenantId, Guid surveyId, Func<Survey?, Task<T>> action, CancellationToken ct);
    // Same consistent root lock for results, without SaveChanges or tracked aggregate mutation.
    Task<T> WithReadLockAsync<T>(Guid tenantId, Guid surveyId, Func<Survey?, Task<T>> query, CancellationToken ct);
    void AddResponse(SurveyResponse response);
    Task<bool> HasParticipatedAsync(Guid surveyId, Guid companyId, CancellationToken ct);
    // Only responses stored with the company (surveys that are not anonymous).
    Task<SurveyOwnResponse?> FindCompanyResponseAsync(Guid surveyId, Guid companyId, CancellationToken ct);
    void AddParticipation(SurveyParticipation participation);
    Task<PageResult<SurveySummary>> ListAsync(Guid tenantId, PageRequest page, string? status, ContentReaderContext? reader, DateTimeOffset now, CancellationToken ct, string? view = null);
}

public sealed record SurveyAnswerAggregate(long Answered, long Numeric, double? Average);
public sealed record SurveyResultData(long Total, IReadOnlyDictionary<Guid, SurveyAnswerAggregate> Answers, IReadOnlyDictionary<Guid, long> Choices, long Participating, long? EligibleParticipating);
public interface ISurveyResultStore
{
    Task<SurveyResultData> ReadResultsAsync(Guid surveyId, IReadOnlyList<Guid>? eligible, CancellationToken ct);
    Task<PageResult<SurveyTextAnswer>> TextAnswersAsync(Guid surveyId, Guid questionId, PageRequest page, CancellationToken ct);
    Task<PageResult<SurveyResponseDetail>> ResponsesAsync(Guid tenantId, Guid surveyId, PageRequest page, CancellationToken ct);
}

/// <param name="NextAfter">Cursor for the next page (the last company of this one).</param>
public sealed record SurveyMemberPage(Guid[] CompanyIds, Guid[] AccountIds, bool HasMore, Guid? NextAfter = null);
public interface ISurveyAudiencePageReader
{
    Task<SurveyMemberPage> PageAsync(Survey survey, int page, Guid? after, CancellationToken ct);
}
