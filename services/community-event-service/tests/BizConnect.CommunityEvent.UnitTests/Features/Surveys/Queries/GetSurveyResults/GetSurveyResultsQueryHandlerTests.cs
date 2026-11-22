using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResults;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.GetSurveyResults;

public sealed class GetSurveyResultsQueryHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetSurveyResultsQueryHandlerTests() { requests.Returns(membership.Reader); }

    private Task<SurveyResults> Read(GetSurveyResultsQuery request, CancellationToken ct = default) =>
        new GetSurveyResultsQueryHandler(store, store, access, store).Handle(request, ct);

    [Fact]
    public async Task AggregatesParticipation()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        store.Result = new(2, new Dictionary<Guid, SurveyAnswerAggregate>(), new Dictionary<Guid, long>(), 1, 1);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        Assert.Equal(2, result.TotalResponses);
        Assert.Equal(100m, result.ParticipationRate);
        Assert.Single(result.Questions);
        Assert.Equal(1, store.ReadLocks);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task KeepsHistoricalResultsWhenDirectoryUnavailable()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        store.DirectoryFailure = new ExternalDependencyUnavailableException();
        store.Result = new(3, new Dictionary<Guid, SurveyAnswerAggregate>(), new Dictionary<Guid, long>(), 2, null);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        Assert.Equal(3, result.TotalResponses);
        Assert.Null(result.EligibleCompanies);
        Assert.Null(result.ParticipationRate);
    }

    [Fact]
    public async Task UnknownSurveyIsNotFound()
    {
        store.SeedSurvey(SurveyStatus.CLOSED);

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.Tenant, Guid.NewGuid())));
    }

    [Fact]
    public async Task ResultsRequireSurveyReadPermission()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Read(new(TestData.Tenant, s.SurveyId)));
        Assert.Equal(0, store.ReadLocks);
    }

    [Fact]
    public async Task LegacyAnonymousParticipationIsUnknown()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED, anonymous: true);
        store.Result = new(3, new Dictionary<Guid, SurveyAnswerAggregate>(), new Dictionary<Guid, long>(), 1, 1);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        Assert.Equal(3, result.TotalResponses);
        Assert.Null(result.ParticipatingCompanies);
        Assert.Null(result.ParticipationRate);
    }

    [Fact]
    public async Task ShowsPerQuestionAggregate()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        var q = s.Questions.Single();
        store.Result = new(4, new Dictionary<Guid, SurveyAnswerAggregate> { [q.QuestionId] = new(4, 4, 3.5) }, new Dictionary<Guid, long>(), 1, 1);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        var question = Assert.Single(result.Questions);
        Assert.Equal((4L, 3.5), (question.AnsweredCount, question.Average));
    }

    [Fact]
    public async Task NoEligibleCompaniesGivesNoRate()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        store.Eligible = [];
        store.Result = new(1, new Dictionary<Guid, SurveyAnswerAggregate>(), new Dictionary<Guid, long>(), 1, 0);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        Assert.Equal(0, result.EligibleCompanies);
        Assert.Null(result.ParticipationRate);
    }

    [Fact]
    public async Task OtherAssociationCannotReadResults()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(Guid.NewGuid(), s.SurveyId)));
        Assert.Equal(0, store.ReadLocks);
    }
}
