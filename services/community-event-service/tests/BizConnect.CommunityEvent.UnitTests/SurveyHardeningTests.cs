using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Surveys;
using BizConnect.CommunityEvent.Application.Surveys.Commands.SubmitSurveyResponse;
using BizConnect.CommunityEvent.Application.Surveys.Queries.GetSurveyParticipation;
using BizConnect.CommunityEvent.Application.Surveys.Queries.GetSurveyResults;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class SurveyHardeningTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 15, 0, 0, 0, TimeSpan.Zero);
    private static Survey Create(bool anonymous = false, string type = "RATING") => Survey.Create(Guid.NewGuid(), Guid.NewGuid(),
        "Feedback", null, anonymous, Now.AddMinutes(-1), Now.AddDays(1), [new(SurveyAudienceType.ALL_MEMBERS)], [new("Question", EnumText.Parse<SurveyQuestionType>(type), true)], Now);

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(2.5)]
    [InlineData(6)]
    [InlineData(100)]
    public void Rating_rejects_values_outside_integer_scale(decimal rating)
    {
        var survey = Create(); survey.Open(Now);
        Assert.Throws<ArgumentException>(() => SurveyResponse.Submit(survey, Guid.NewGuid(), Guid.NewGuid(),
            [new(survey.Questions.Single().QuestionId, NumberValue: rating)], Now));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Rating_accepts_both_boundaries(decimal rating)
    {
        var survey = Create(); survey.Open(Now);
        Assert.Equal(rating, SurveyResponse.Submit(survey, Guid.NewGuid(), Guid.NewGuid(),
            [new(survey.Questions.Single().QuestionId, NumberValue: rating)], Now).Answers.Single().NumberValue);
    }

    [Fact]
    public void Company_target_is_rejected_before_opening() =>
        Assert.Throws<ArgumentException>(() => Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Feedback", null, false,
            null, null, [new((SurveyAudienceType)999, Guid.NewGuid())], [], Now));

    [Fact]
    public void Scheduled_and_expired_statuses_match_actual_answer_window()
    {
        var survey = Create();
        survey.Update("Feedback", null, false, Now.AddHours(1), Now.AddHours(2), [new(SurveyAudienceType.ALL_MEMBERS)], [new("Q", SurveyQuestionType.TEXT, true)]);
        survey.Open(Now);
        Assert.Equal("SCHEDULED", survey.DisplayStatus(Now));
        Assert.False(survey.AcceptsResponses(Now));
        Assert.Equal("OPEN", survey.DisplayStatus(Now.AddHours(1)));
        Assert.True(survey.AcceptsResponses(Now.AddHours(1)));
        Assert.Equal("CLOSED", survey.DisplayStatus(Now.AddHours(2)));
        Assert.False(survey.AcceptsResponses(Now.AddHours(2)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Concurrent_submissions_from_same_company_create_only_one_response(bool anonymous)
    {
        var f = new Fixture(anonymous);
        var receipts = await Task.WhenAll(f.Submit(), f.Submit());
        Assert.Single(f.Repository.Responses);
        Assert.Single(f.Repository.Participants);
        Assert.Single(receipts, r => r.AlreadySubmitted);
        var replay = receipts.Single(r => r.AlreadySubmitted);
        Assert.Null(replay.ResponseId); Assert.Null(replay.SubmittedAt);
        if (anonymous)
        {
            Assert.Null(f.Repository.Responses[0].AccountId);
            Assert.Null(f.Repository.Responses[0].CompanyId);
        }
        f.Survey.Close(Now);
        Assert.True((await f.Submit()).AlreadySubmitted);
        var page = await new GetSurveyParticipationQueryHandler(f.Repository, f.Access, new Clock())
            .Handle(new(f.Survey.TenantId, f.Survey.SurveyId), default);
        Assert.True(page.AlreadySubmitted); Assert.Empty(page.Questions);
    }

    [Fact]
    public async Task Invalid_answers_do_not_consume_participation()
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<ArgumentException>(() => f.Submit([]));
        Assert.Empty(f.Repository.Participants);
        Assert.Empty(f.Repository.Responses);
        Assert.False((await f.Submit()).AlreadySubmitted);
    }

    [Fact]
    public async Task Previous_participation_does_not_bypass_current_membership_checks()
    {
        var f = new Fixture(); await f.Submit(); f.Membership.Active = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Submit());
        Assert.Single(f.Repository.Responses);
    }

    [Fact]
    public void Anonymous_participation_schema_has_no_answer_link_or_timestamp()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var entity = db.Model.FindEntityType(typeof(SurveyParticipation))!;
        Assert.Equal(new[] { "CompanyId", "SurveyId" }, entity.GetProperties().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(2, entity.FindPrimaryKey()!.Properties.Count);
    }

    [Fact]
    public async Task Historical_results_do_not_require_an_active_survey_package()
    {
        var f = new Fixture(); var policy = new RejectingPolicy();
        var result = new SurveyResults(f.Survey.SurveyId, 0, []);
        var behavior = new PackageAccessBehavior<GetSurveyResultsQuery, SurveyResults>(f.Actor, policy);
        Assert.Same(result, await behavior.Handle(new(f.Survey.TenantId, f.Survey.SurveyId), _ => Task.FromResult(result), default));
        Assert.Equal(0, policy.Calls);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            new PackageAccessBehavior<SubmitSurveyResponseCommand, SurveySubmissionReceipt>(f.Actor, policy)
                .Handle(new(f.Survey.TenantId, f.Survey.SurveyId, new([])), _ => Task.FromResult(new SurveySubmissionReceipt(null, null)), default));
        Assert.Equal(1, policy.Calls);
    }

    [Theory]
    [InlineData(null, "OPEN")]
    [InlineData("pending", "OPEN")]
    [InlineData("submitted", null)]
    public async Task Reader_view_keeps_authenticated_company_and_server_paging(string? view, string? status)
    {
        var f = new Fixture();
        var result = await new BizConnect.CommunityEvent.Application.Surveys.Queries.GetAvailableSurveys.GetAvailableSurveysQueryHandler(f.Repository, f.Access, new Clock())
            .Handle(new(f.Survey.TenantId, new PageRequest(2, 12), view), default);
        Assert.Equal(view, f.Repository.ListView);
        Assert.Equal(status, f.Repository.ListStatus);
        Assert.Equal(f.Actor.CompanyId, f.Repository.ListCompany);
        Assert.Equal(2, result.Page); Assert.Equal(12, result.PageSize);
        await Assert.ThrowsAsync<ForbiddenException>(() => new BizConnect.CommunityEvent.Application.Surveys.Queries.GetAvailableSurveys.GetAvailableSurveysQueryHandler(f.Repository, f.Access, new Clock())
            .Handle(new(Guid.NewGuid(), new PageRequest(1, 12), view), default));
    }
    [Theory]
    [InlineData("DRAFT")]
    [InlineData("all-companies")]
    public async Task Invalid_participant_filters_are_rejected_instead_of_falling_back_to_all_records(string view)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => new BizConnect.CommunityEvent.Application.Surveys.Queries.GetAvailableSurveys.GetAvailableSurveysQueryHandler(null!, null!, new Clock())
            .Handle(new(Guid.NewGuid(), new PageRequest(1, 12), view), default));
        await Assert.ThrowsAsync<ArgumentException>(() => new BizConnect.CommunityEvent.Application.Voting.Queries.GetAvailableVotingSessions.GetAvailableVotingSessionsQueryHandler(null!, null!, new Clock())
            .Handle(new(Guid.NewGuid(), new PageRequest(1, 12), view), default));
        await Assert.ThrowsAsync<ArgumentException>(() => new BizConnect.CommunityEvent.Application.Events.Queries.GetAvailableEvents.GetAvailableEventsQueryHandler(null!, null!)
            .Handle(new(Guid.NewGuid(), new PageRequest(1, 12), view), default));
    }
    [Fact]
    public async Task Submitted_history_does_not_require_renewing_the_survey_feature_but_pending_tasks_do()
    {
        var f = new Fixture(); var policy = new RejectingPolicy();
        var behavior = new PackageAccessBehavior<BizConnect.CommunityEvent.Application.Surveys.Queries.GetAvailableSurveys.GetAvailableSurveysQuery, PageResult<SurveySummary>>(f.Actor, policy);
        var result = new PageResult<SurveySummary>([], 0, 1, 12);
        Assert.Same(result, await behavior.Handle(new(f.Survey.TenantId, new PageRequest(1, 12), "submitted"), _ => Task.FromResult(result), default));
        Assert.Equal(0, policy.Calls);
        await Assert.ThrowsAsync<ForbiddenException>(() => behavior.Handle(new(f.Survey.TenantId, new PageRequest(1, 12), "pending"), _ => Task.FromResult(result), default));
        Assert.Equal(1, policy.Calls);
    }
    [Fact]
    public void Community_read_model_changes_do_not_require_a_schema_migration()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        Assert.False(db.Database.HasPendingModelChanges());
    }
    private sealed class RejectingPolicy : ICommunityPackagePolicy
    {
        public int Calls;
        public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => throw new ForbiddenException();
        public Task RequireAsync(Guid tenant, string code, CancellationToken ct) { Calls++; throw new ForbiddenException(); }
    }
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class Actor(Guid tenant) : ICurrentActor
    {
        public bool IsAuthenticated => true;
        public Guid? AccountId { get; } = Guid.NewGuid();
        public Guid? CompanyId { get; } = Guid.NewGuid();
        public Guid? TenantId => tenant;
        public string Role => "BUSINESS_OWNER";
        public string Scope => "COMPANY";
        public IReadOnlySet<string> Permissions => new HashSet<string>();
    }
    private sealed class Membership : IContentMembershipBoundary
    {
        public bool Active = true;
        public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) => Task.FromResult(true);
        public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct) =>
            Task.FromResult(new ContentReaderContext(tenantId, accountId, companyId, true, Active, []));
    }
    private sealed class Fixture
    {
        public Survey Survey { get; }
        public Store Repository { get; }
        public Actor Actor { get; }
        public Membership Membership { get; } = new();
        public SurveyAccess Access { get; }
        public Fixture(bool anonymous = false)
        {
            Survey = Create(anonymous); Survey.Open(Now);
            Actor = new(Survey.TenantId); Repository = new(Survey); Access = new(Actor, Membership);
        }
        public Task<SurveySubmissionReceipt> Submit(SurveyAnswerInput[]? answers = null) =>
            new SubmitSurveyResponseCommandHandler(Repository, Access, new Clock()).Handle(new(Survey.TenantId, Survey.SurveyId,
                new(answers ?? [new(Survey.Questions.Single().QuestionId, NumberValue: 3)])), default);
    }
    private sealed class Store(Survey survey) : ISurveyRepository
    {
        private readonly SemaphoreSlim gate = new(1);
        public string? ListView, ListStatus;
        public Guid? ListCompany;
        public List<SurveyResponse> Responses { get; } = [];
        public HashSet<Guid> Participants { get; } = [];
        public Task<Survey?> FindAsync(Guid tenant, Guid id, CancellationToken ct) => Task.FromResult<Survey?>(survey);
        public async Task<T> WithLockedAsync<T>(Guid tenant, Guid id, Func<Survey, Task<T>> action, CancellationToken ct)
        { await gate.WaitAsync(ct); try { return await action(survey); } finally { gate.Release(); } }
        public Task<T> WithReadLockAsync<T>(Guid tenant, Guid id, Func<Survey, Task<T>> query, CancellationToken ct) => WithLockedAsync(tenant, id, query, ct);
        public void AddResponse(SurveyResponse response) => Responses.Add(response);
        public Task<bool> HasParticipatedAsync(Guid id, Guid company, CancellationToken ct) => Task.FromResult(Participants.Contains(company));
        public void RecordParticipation(Guid id, Guid company) => Participants.Add(company);
        public void AnnounceOpened(Survey survey, DateTimeOffset now) => throw new NotSupportedException();
        public Task CreateAsync(Survey survey, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<SurveySummary>> ListAsync(Guid tenant, PageRequest page, string? status, ContentReaderContext? reader, DateTimeOffset now, CancellationToken ct, string? view = null)
        {
            ListView = view; ListStatus = status; ListCompany = reader?.CompanyId;
            return Task.FromResult(new PageResult<SurveySummary>([], 0, page.Page, page.PageSize));
        }
        public Task<SurveyResults> ResultsAsync(Survey survey, CancellationToken ct, IReadOnlyList<Guid>? eligible = null) => throw new NotSupportedException();
        public Task<PageResult<SurveyTextAnswer>> TextAnswersAsync(Survey survey, Guid question, PageRequest page, CancellationToken ct) => throw new NotSupportedException();
    }
}
