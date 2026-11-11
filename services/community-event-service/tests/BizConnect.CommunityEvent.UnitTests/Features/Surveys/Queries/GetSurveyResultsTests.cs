using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResults;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries;

// FN-045-04 View survey results
public sealed class GetSurveyResultsTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetSurveyResultsTests() { requests.Returns(membership.Reader); }

    private Task<SurveyResults> Read(GetSurveyResultsQuery request, CancellationToken ct = default) =>
        new GetSurveyResultsQueryHandler(store, store, access, store).Handle(request, ct);

    [Fact, UnitCase("FN-045-04", "UTCID01", "N", Pre = "Closed survey; 2 responses; the 1 eligible company took part", Input = "View results",
        Return = "TotalResponses 2; participation rate 100%; read under lock; nothing saved", Exception = "None")]
    public async Task FN045_04_UTCID01_AggregatesParticipation()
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

    [Fact, UnitCase("FN-045-04", "UTCID05", "A", Pre = "Closed survey; company directory unavailable", Input = "View results",
        Return = "Historical totals still shown (3 responses); eligible companies and rate unknown", Exception = "None")]
    public async Task FN045_04_UTCID05_KeepsHistoricalResultsWhenDirectoryUnavailable()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        store.DirectoryFailure = new ExternalDependencyUnavailableException();
        store.Result = new(3, new Dictionary<Guid, SurveyAnswerAggregate>(), new Dictionary<Guid, long>(), 2, null);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        Assert.Equal(3, result.TotalResponses);
        Assert.Null(result.EligibleCompanies);
        Assert.Null(result.ParticipationRate);
    }

    [Fact, UnitCase("FN-045-04", "UTCID07", "A", Pre = "One closed survey", Input = "GetSurveyResults for an unknown survey id",
        Return = "No results", Exception = "NotFoundException")]
    public async Task FN045_04_UTCID07_UnknownSurveyIsNotFound()
    {
        store.SeedSurvey(SurveyStatus.CLOSED);

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.Tenant, Guid.NewGuid())));
    }

    [Fact, UnitCase("FN-045-04", "UTCID08", "A", Pre = "Caller lacks SURVEY_READ", Input = "GetSurveyResults",
        Return = "No aggregate read", Exception = "ForbiddenException")]
    public async Task FN045_04_UTCID08_ResultsRequireSurveyReadPermission()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Read(new(TestData.Tenant, s.SurveyId)));
        Assert.Equal(0, store.ReadLocks);
    }

    [Fact, UnitCase("FN-045-04", "UTCID03", "N", Pre = "Anonymous survey with legacy responses lacking company identity (1 of 3 known)", Input = "GetSurveyResults",
        Return = "Total shown; participation reported as unknown", Exception = "None")]
    public async Task FN045_04_UTCID03_LegacyAnonymousParticipationIsUnknown()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED, anonymous: true);
        store.Result = new(3, new Dictionary<Guid, SurveyAnswerAggregate>(), new Dictionary<Guid, long>(), 1, 1);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        Assert.Equal(3, result.TotalResponses);
        Assert.Null(result.ParticipatingCompanies);
        Assert.Null(result.ParticipationRate);
    }

    [Fact, UnitCase("FN-045-04", "UTCID04", "N", Pre = "Closed survey; 4 answers to the question, average 3.5", Input = "GetSurveyResults",
        Return = "Question shows answered count 4 and average 3.5", Exception = "None")]
    public async Task FN045_04_UTCID04_ShowsPerQuestionAggregate()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        var q = s.Questions.Single();
        store.Result = new(4, new Dictionary<Guid, SurveyAnswerAggregate> { [q.QuestionId] = new(4, 4, 3.5) }, new Dictionary<Guid, long>(), 1, 1);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        var question = Assert.Single(result.Questions);
        Assert.Equal((4L, 3.5), (question.AnsweredCount, question.Average));
    }

    [Fact, UnitCase("FN-045-04", "UTCID11", "B", Pre = "Closed survey; audience currently has 0 eligible companies", Input = "GetSurveyResults",
        Return = "EligibleCompanies 0; participation rate not computed (no division by zero)", Exception = "None")]
    public async Task FN045_04_UTCID11_NoEligibleCompaniesGivesNoRate()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        store.Eligible = [];
        store.Result = new(1, new Dictionary<Guid, SurveyAnswerAggregate>(), new Dictionary<Guid, long>(), 1, 0);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        Assert.Equal(0, result.EligibleCompanies);
        Assert.Null(result.ParticipationRate);
    }

    [Fact, UnitCase("FN-045-04", "UTCID09", "A", Pre = "Survey belongs to this association", Input = "GetSurveyResults from another association",
        Return = "No results", Exception = "NotFoundException (tenant isolation)")]
    public async Task FN045_04_UTCID09_OtherAssociationCannotReadResults()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(Guid.NewGuid(), s.SurveyId)));
        Assert.Equal(0, store.ReadLocks);
    }
}
