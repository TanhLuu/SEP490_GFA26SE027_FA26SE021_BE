using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurvey;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries;

// FN-045-03 Participate and view response status
public sealed class GetSurveyTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetSurveyTests() { requests.Returns(membership.Reader); }

    [Fact, UnitCase("FN-045-03", "UTCID03", "N", Pre = "Survey with one question", Input = "Open the survey",
        Return = "Questionnaire returned; access checked once", Exception = "None")]
    public async Task FN045_03_UTCID03_ReturnsQuestionnaire()
    {
        var s = store.SeedSurvey();

        var result = await new GetSurveyQueryHandler(store, access, clock).Handle(new(TestData.Tenant, s.SurveyId), default);

        Assert.Equal(s.SurveyId, result.SurveyId);
        Assert.Equal(s.Questions.Single().QuestionId, Assert.Single(result.Questions).QuestionId);
        Assert.Single(access.Calls);
    }
}
