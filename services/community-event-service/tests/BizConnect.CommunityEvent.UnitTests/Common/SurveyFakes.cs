using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal static class SurveyData
{
    public static SurveyWriteRequest Request() => new("Member survey", OpensAt: TestData.Now.AddHours(-1), ClosesAt: TestData.Now.AddHours(1), Audiences: [new(SurveyAudienceType.ALL_MEMBERS)], Questions: [new("Feedback", SurveyQuestionType.TEXT, true)]);
    public static Survey Survey(SurveyStatus status = SurveyStatus.DRAFT, bool anonymous = false)
    {
        var r = Request(); var s = SurveyRules.Create(TestData.Tenant, TestData.Account, r.Title, r.Description, anonymous, r.OpensAt, r.ClosesAt, r.Audiences!, r.Questions!, TestData.Now.AddDays(-1));
        if (status is SurveyStatus.OPEN or SurveyStatus.CLOSED) SurveyRules.Open(s, TestData.Now);
        if (status == SurveyStatus.CLOSED) SurveyRules.Close(s, TestData.Now);
        if (status == SurveyStatus.CANCELLED) SurveyRules.Cancel(s);
        return s;
    }
    public static Survey Clone(Survey s)
    {
        var x = SurveyRules.Create(s.TenantId, s.CreatedByAccountId, s.Title, s.Description, s.AnonymousResponse, s.OpensAt, s.ClosesAt, s.Audiences.Select(a => new SurveyAudienceInput(a.AudienceType, a.AudienceId)).ToArray(), s.Questions.Select(q => new SurveyQuestionInput(q.QuestionText, q.QuestionType, q.IsRequired, q.SortOrder, q.Options.Select(o => new SurveyOptionInput(o.OptionText, o.SortOrder)).ToArray())).ToArray(), s.CreatedAt);
        x.SurveyId = s.SurveyId; x.Status = s.Status;
        foreach (var (a,b) in x.Questions.Zip(s.Questions)) { a.QuestionId = b.QuestionId; a.SurveyId = s.SurveyId; foreach (var (o,p) in a.Options.Zip(b.Options)) { o.OptionId = p.OptionId; o.QuestionId = b.QuestionId; } }
        return x;
    }
}
internal sealed class SurveyStore : ISurveyStore, ISurveyResultStore, ISurveyAudienceDirectory, ISurveyAudiencePageReader
{
    internal Survey SeedSurvey(SurveyStatus status = SurveyStatus.DRAFT, bool anonymous = false)
    {
        var survey = SurveyData.Survey(status, anonymous);
        Surveys.Add(survey);
        return survey;
    }

    public List<Survey> Surveys { get; } = [];
    public List<SurveyResponse> Responses { get; } = [];
    public List<SurveyParticipation> Participations { get; } = [];
    public int Saves { get; private set; }
    public int ReadLocks { get; private set; }
    public Action? BeforeLock { get; set; }
    public ContentReaderContext? LastReader { get; private set; }
    public string? LastStatus { get; private set; }
    public Exception? DirectoryFailure { get; set; }
    public SurveyResultData? Result { get; set; }
    public Guid[] Eligible { get; set; } = [TestData.Company];
    public SurveyMemberPage AudiencePage { get; set; } = new([TestData.Company], [TestData.Account], false);
    private Survey? Find(Guid tenant, Guid id) => Surveys.SingleOrDefault(s => s.TenantId == tenant && s.SurveyId == id);
    public Task CreateAsync(Survey survey, CancellationToken ct) { Surveys.Add(survey); Saves++; return Task.CompletedTask; }
    public Task<Survey?> FindAsync(Guid tenantId, Guid surveyId, CancellationToken ct) { var s = Find(tenantId, surveyId); return Task.FromResult(s is null ? null : SurveyData.Clone(s)); }
    public async Task<T> WithLockedAsync<T>(Guid tenantId, Guid surveyId, Func<Survey?, Task<T>> action, CancellationToken ct)
    {
        BeforeLock?.Invoke(); var s = Find(tenantId, surveyId); var working = s is null ? null : SurveyData.Clone(s); var responses = Responses.Count; var participants = Participations.Count;
        try { var result = await action(working); if (s is not null) Surveys[Surveys.IndexOf(s)] = working!; Saves++; return result; }
        catch { Responses.RemoveRange(responses, Responses.Count - responses); Participations.RemoveRange(participants, Participations.Count - participants); throw; }
    }
    public Task<T> WithReadLockAsync<T>(Guid tenantId, Guid surveyId, Func<Survey?, Task<T>> query, CancellationToken ct) { ReadLocks++; var s = Find(tenantId, surveyId); return query(s is null ? null : SurveyData.Clone(s)); }
    public void AddResponse(SurveyResponse response) => Responses.Add(response);
    public Task<bool> HasParticipatedAsync(Guid surveyId, Guid companyId, CancellationToken ct) => Task.FromResult(Participations.Any(p => p.SurveyId == surveyId && p.CompanyId == companyId));
    public Task<SurveyOwnResponse?> FindCompanyResponseAsync(Guid surveyId, Guid companyId, CancellationToken ct)
    {
        var response = Responses.Where(r => r.SurveyId == surveyId && r.CompanyId == companyId).OrderByDescending(r => r.SubmittedAt).FirstOrDefault();
        return Task.FromResult(response is null ? null : new SurveyOwnResponse(response.SubmittedAt, response.Answers.Select(a => new SurveyOwnAnswerDto(a.QuestionId, a.TextValue, a.NumberValue, a.Options.Select(o => o.OptionId).ToList())).ToList()));
    }
    public void AddParticipation(SurveyParticipation participation) { if (Participations.Any(p => p.SurveyId == participation.SurveyId && p.CompanyId == participation.CompanyId)) throw new ConflictException(); Participations.Add(participation); }
    public Task<PageResult<SurveySummary>> ListAsync(Guid tenantId, PageRequest page, string? status, ContentReaderContext? reader, DateTimeOffset now, CancellationToken ct, string? view = null)
    {
        LastReader = reader; LastStatus = status;
        var rows = Surveys.Where(s => s.TenantId == tenantId && (status is null || SurveyRules.DisplayStatus(s, now) == status) && (reader is null || SurveyWorkflowRules.Matches(s, reader))).ToArray();
        return Task.FromResult(new PageResult<SurveySummary>(rows.Skip(page.Offset).Take(page.PageSize).Select(s => new SurveySummary(s.SurveyId, s.TenantId, s.Title, SurveyRules.DisplayStatus(s, now), s.AnonymousResponse, s.OpensAt, s.ClosesAt, s.CreatedAt)).ToArray(), rows.Length, page.Page, page.PageSize));
    }
    public Task<SurveyResultData> ReadResultsAsync(Guid surveyId, IReadOnlyList<Guid>? eligible, CancellationToken ct) => Task.FromResult(Result ?? new(Responses.LongCount(r => r.SurveyId == surveyId), new Dictionary<Guid, SurveyAnswerAggregate>(), new Dictionary<Guid, long>(), Participations.LongCount(p => p.SurveyId == surveyId), eligible is null ? null : Participations.LongCount(p => p.SurveyId == surveyId && eligible.Contains(p.CompanyId))));
    public Task<PageResult<SurveyTextAnswer>> TextAnswersAsync(Guid surveyId, Guid questionId, PageRequest page, CancellationToken ct)
    {
        var rows = Responses.Where(r => r.SurveyId == surveyId).SelectMany(r => r.Answers).Where(a => a.QuestionId == questionId && a.TextValue is not null).Select(a => new SurveyTextAnswer(a.TextValue!)).ToArray();
        return Task.FromResult(new PageResult<SurveyTextAnswer>(rows.Skip(page.Offset).Take(page.PageSize).ToArray(), rows.Length, page.Page, page.PageSize));
    }
    public Task<IReadOnlyList<Guid>> CompaniesAsync(Survey survey, CancellationToken ct) => DirectoryFailure is null ? Task.FromResult<IReadOnlyList<Guid>>(Eligible) : Task.FromException<IReadOnlyList<Guid>>(DirectoryFailure);
    public Task<PageResult<SurveyResponseDetail>> ResponsesAsync(Guid tenantId, Guid surveyId, PageRequest page, CancellationToken ct)
    {
        var rows = Responses.Where(r => r.SurveyId == surveyId && Surveys.Any(s => s.TenantId == tenantId && s.SurveyId == surveyId && !s.AnonymousResponse))
            .OrderByDescending(r => r.SubmittedAt).ThenBy(r => r.ResponseId).ToArray();
        return Task.FromResult(new PageResult<SurveyResponseDetail>(rows.Skip(page.Offset).Take(page.PageSize)
            .Select(r => new SurveyResponseDetail(r.ResponseId, r.AccountId, r.CompanyId, r.SubmittedAt,
                r.Answers.Select(a => new SurveyOwnAnswerDto(a.QuestionId, a.TextValue, a.NumberValue, a.Options.Select(o => o.OptionId).ToArray())).ToArray())).ToArray(),
            rows.Length, page.Page, page.PageSize));
    }
    public List<Guid?> AudienceAfters { get; } = [];
    public Task<SurveyMemberPage> PageAsync(Survey survey, int page, Guid? after, CancellationToken ct) { AudienceAfters.Add(after); return Task.FromResult(AudiencePage); }
}
