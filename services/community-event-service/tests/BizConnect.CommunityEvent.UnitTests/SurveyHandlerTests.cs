using System.Security.Claims;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Surveys;
using BizConnect.CommunityEvent.Application.Surveys.Commands.OpenSurvey;
using BizConnect.CommunityEvent.Application.Surveys.Commands.SubmitSurveyResponse;
using BizConnect.CommunityEvent.Application.Surveys.Queries.GetSurveyResults;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Surveys;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class SurveyHandlerTests
{
    [Fact]
    public async Task SubmissionResolvesOutsideLockAndStagesOneAnonymousAggregateWithCancellation()
    {
        var store = new Store();
        store.Survey.Open(DateTimeOffset.UtcNow);
        var boundary = new Boundary(store);
        using var cancellation = new CancellationTokenSource();
        var handler = Submit(store, boundary);
        var question = store.Survey.Questions.Single();
        var receipt = await handler.Handle(new(store.Tenant, store.Survey.SurveyId,
            new([new(question.QuestionId, OptionIds: [question.Options.First().OptionId])])), cancellation.Token);
        var response = Assert.Single(store.Responses);
        Assert.Equal(response.ResponseId, receipt.ResponseId);
        Assert.Null(response.AccountId);
        Assert.Null(response.CompanyId);
        Assert.Single(Assert.Single(response.Answers).Options);
        Assert.Equal(1, store.WriteLocks);
        Assert.Equal(1, store.Commits);
        Assert.All(store.Tokens.Append(boundary.Token), token => Assert.Equal(cancellation.Token, token));
    }

    [Fact]
    public async Task SubmissionFailsClosedAndRechecksLifecycleAfterExternalResolution()
    {
        var store = new Store();
        store.Survey.Open(DateTimeOffset.UtcNow);
        var boundary = new Boundary(store);
        var handler = Submit(store, boundary);
        var request = new SubmitSurveyResponseCommand(store.Tenant, store.Survey.SurveyId, new([]));
        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(request with { TenantId = Guid.NewGuid() }, default));
        boundary.Unavailable = true;
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => handler.Handle(request, default));
        Assert.Equal(0, store.WriteLocks);
        boundary.Unavailable = false;
        await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(request, default));
        boundary.OnResolve = () => store.Survey.Close(DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<SurveyStateException>(() => handler.Handle(request, default));
        Assert.Empty(store.Responses);
        Assert.Equal(0, store.Commits);
    }

    [Fact]
    public async Task OpenRejectsAudienceChangedDuringValidationOutsideLock()
    {
        var store = new Store();
        var boundary = new Boundary(store)
        {
            OnValidate = () => store.Survey.Update("Changed", null, true, null, null,
                [new("COMPANY", Guid.NewGuid())], Store.Questions)
        };
        var handler = new OpenSurveyCommandHandler(store, new CommunityAccessAuthorizer(store.Actor("ASSOCIATION_ADMIN")),
            new(boundary), TimeProvider.System);
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(new(store.Tenant, store.Survey.SurveyId), default));
        Assert.Equal(1, store.WriteLocks);
        Assert.Equal(0, store.Commits);
    }

    [Fact]
    public async Task ResultsUseConsistentReadLockWithoutWriteCommit()
    {
        var store = new Store();
        var handler = new GetSurveyResultsQueryHandler(store, new CommunityAccessAuthorizer(store.Actor("ASSOCIATION_ADMIN")));
        using var cancellation = new CancellationTokenSource();
        var result = await handler.Handle(new(store.Tenant, store.Survey.SurveyId), cancellation.Token);
        Assert.Equal(store.Survey.SurveyId, result.SurveyId);
        Assert.Equal(1, store.ReadLocks);
        Assert.Equal(0, store.WriteLocks);
        Assert.Equal(0, store.Commits);
        Assert.All(store.Tokens, token => Assert.Equal(cancellation.Token, token));
        Assert.Equal("DRAFT", store.Survey.Status);
    }

    private static SubmitSurveyResponseCommandHandler Submit(Store store, Boundary boundary) =>
        new(store, new SurveyAccess(store.Actor("BUSINESS_OWNER"), boundary), TimeProvider.System);

    private sealed class Boundary(Store store) : IContentMembershipBoundary
    {
        public bool Unavailable { get; set; }
        public Action? OnResolve { get; set; }
        public Action? OnValidate { get; set; }
        public CancellationToken Token { get; private set; }
        public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct)
        {
            Assert.False(store.InLock);
            Token = ct;
            OnValidate?.Invoke();
            return Task.FromResult(true);
        }
        public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct)
        {
            Assert.False(store.InLock);
            Token = ct;
            if (Unavailable) throw new ExternalDependencyUnavailableException();
            OnResolve?.Invoke();
            return Task.FromResult(new ContentReaderContext(tenantId, accountId, companyId, true, true, [], []));
        }
    }

    // Transaction counts verify orchestration only; rollback is tested against relational storage.
    private sealed class Store : ISurveyRepository
    {
        public static readonly SurveyQuestionInput[] Questions = [new("Choice", "SINGLE_CHOICE", true, Options: [new("A"), new("B")])];
        public Guid Tenant { get; } = Guid.NewGuid();
        private Guid Account { get; } = Guid.NewGuid();
        private Guid Company { get; } = Guid.NewGuid();
        public Survey Survey { get; }
        public bool InLock { get; private set; }
        public int WriteLocks { get; private set; }
        public int ReadLocks { get; private set; }
        public int Commits { get; private set; }
        public List<CancellationToken> Tokens { get; } = [];
        public List<SurveyResponse> Responses { get; } = [];
        public Store() => Survey = Survey.Create(Tenant, Account, "Feedback", null, true, null, null,
            [new("COMPANY", Company)], Questions, DateTimeOffset.UtcNow);
        public ICurrentActor Actor(string role) => new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(
            [new("sub", Account.ToString()), new("tenant_id", Tenant.ToString()), new("company_id", Company.ToString()),
                new("role", role)], "test")));
        public Task<Survey?> FindAsync(Guid tenantId, Guid surveyId, CancellationToken ct)
        {
            Tokens.Add(ct);
            var copy = Survey.Create(Tenant, Account, Survey.Title, null, true, null, null,
                Survey.Audiences.Select(a => new SurveyAudienceInput(a.AudienceType, a.AudienceId)).ToArray(), Questions, DateTimeOffset.UtcNow);
            if (Survey.Status == "OPEN") copy.Open(DateTimeOffset.UtcNow);
            return Task.FromResult<Survey?>(copy);
        }
        public async Task<T> WithLockedAsync<T>(Guid tenantId, Guid surveyId, Func<Survey, Task<T>> action, CancellationToken ct)
        {
            Tokens.Add(ct);
            WriteLocks++;
            InLock = true;
            try { var result = await action(Survey); Commits++; return result; }
            finally { InLock = false; }
        }
        public Task<T> WithReadLockAsync<T>(Guid tenantId, Guid surveyId, Func<Survey, Task<T>> query, CancellationToken ct)
        {
            Tokens.Add(ct);
            ReadLocks++;
            return query(Survey);
        }
        public void AddResponse(SurveyResponse response) { Assert.True(InLock); Responses.Add(response); }
        public Task<SurveyResults> ResultsAsync(Survey survey, CancellationToken ct)
        {
            Tokens.Add(ct);
            return Task.FromResult(new SurveyResults(survey.SurveyId, 0, []));
        }
        public Task CreateAsync(Survey survey, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<SurveySummary>> ListAsync(Guid tenantId, PageRequest page, string? status,
            ContentReaderContext? reader, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
    }
}
