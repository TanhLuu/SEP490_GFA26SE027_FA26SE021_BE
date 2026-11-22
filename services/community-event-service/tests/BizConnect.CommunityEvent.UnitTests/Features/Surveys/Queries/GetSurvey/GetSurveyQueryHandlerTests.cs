using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurvey;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.GetSurvey;

public sealed class GetSurveyQueryHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetSurveyQueryHandlerTests() { requests.Returns(membership.Reader); }

    [Fact]
    public async Task ReturnsQuestionnaire()
    {
        var s = store.SeedSurvey();

        var result = await new GetSurveyQueryHandler(store, access, clock).Handle(new(TestData.Tenant, s.SurveyId), default);

        Assert.Equal(s.SurveyId, result.SurveyId);
        Assert.Equal(s.Questions.Single().QuestionId, Assert.Single(result.Questions).QuestionId);
        Assert.Single(access.Calls);
    }
}
