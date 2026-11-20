using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetAvailableSurveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.GetAvailableSurveys;

public sealed class GetAvailableSurveysQueryHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetAvailableSurveysQueryHandlerTests() { requests.Returns(membership.Reader); }

    [Fact]
    public async Task PassesVerifiedReaderToStore()
    {
        store.Surveys.Add(SurveyData.Survey(SurveyStatus.OPEN));

        var result = await new GetAvailableSurveysQueryHandler(requests, store, clock).Handle(new(TestData.Tenant, new(), "pending"), default);

        Assert.Single(result.Items);
        Assert.Same(membership.Reader, store.LastReader);
        Assert.Equal("OPEN", store.LastStatus);
    }
}
