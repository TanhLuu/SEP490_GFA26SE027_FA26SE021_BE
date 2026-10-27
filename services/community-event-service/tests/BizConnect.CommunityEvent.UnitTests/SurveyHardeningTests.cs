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
