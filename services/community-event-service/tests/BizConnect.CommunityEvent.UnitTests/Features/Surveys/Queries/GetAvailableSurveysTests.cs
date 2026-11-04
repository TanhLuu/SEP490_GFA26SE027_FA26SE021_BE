using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetAvailableSurveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries;

// FN-045-03 Participate in survey
public sealed class GetAvailableSurveysTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetAvailableSurveysTests() { requests.Returns(membership.Reader); }

    [Fact, UnitCase("FN-045-03", "UTCID05", "N", Pre = "Valid stored state", Input = "GetAvailableSurveys: passes Verified Reader To Store",
        Return = "Passes Verified Reader To Store", Exception = "None")]
    public async Task FN045_03_UTCID05_PassesVerifiedReaderToStore()
    {
        store.Surveys.Add(SurveyData.Survey(SurveyStatus.OPEN));

        var result = await new GetAvailableSurveysQueryHandler(requests, store, clock).Handle(new(TestData.Tenant, new(), "pending"), default);

        Assert.Single(result.Items);
        Assert.Same(membership.Reader, store.LastReader);
        Assert.Equal("OPEN", store.LastStatus);
    }
}
