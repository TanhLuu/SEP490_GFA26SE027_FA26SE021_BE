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

    [Fact, UnitCase("FN-045-04", "UTCID01", "N", Pre = "Valid stored state", Input = "GetSurveyResults: aggregates Participation",
        Return = "Aggregates Participation", Exception = "None")]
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

    [Fact, UnitCase("FN-045-04", "UTCID02", "A", Pre = "Valid stored state", Input = "GetSurveyResults: keeps Historical Results When Directory Unavailable",
        Return = "Keeps Historical Results When Directory Unavailable", Exception = "None")]
    public async Task FN045_04_UTCID02_KeepsHistoricalResultsWhenDirectoryUnavailable()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        store.DirectoryFailure = new ExternalDependencyUnavailableException();
        store.Result = new(3, new Dictionary<Guid, SurveyAnswerAggregate>(), new Dictionary<Guid, long>(), 2, null);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        Assert.Equal(3, result.TotalResponses);
        Assert.Null(result.EligibleCompanies);
        Assert.Null(result.ParticipationRate);
    }
}
