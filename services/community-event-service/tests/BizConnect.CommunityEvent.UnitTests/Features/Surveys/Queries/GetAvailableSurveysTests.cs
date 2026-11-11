using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetAvailableSurveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries;

// FN-045-03 Participate and view response status
public sealed class GetAvailableSurveysTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetAvailableSurveysTests() { requests.Returns(membership.Reader); }

    [Fact, UnitCase("FN-045-03", "UTCID02", "N", Pre = "One OPEN survey", Input = "Member lists pending surveys",
        Return = "Survey listed; verified reader passed; status filter OPEN", Exception = "None")]
    public async Task FN045_03_UTCID02_PassesVerifiedReaderToStore()
    {
        store.Surveys.Add(SurveyData.Survey(SurveyStatus.OPEN));

        var result = await new GetAvailableSurveysQueryHandler(requests, store, clock).Handle(new(TestData.Tenant, new(), "pending"), default);

        Assert.Single(result.Items);
        Assert.Same(membership.Reader, store.LastReader);
        Assert.Equal("OPEN", store.LastStatus);
    }
}
