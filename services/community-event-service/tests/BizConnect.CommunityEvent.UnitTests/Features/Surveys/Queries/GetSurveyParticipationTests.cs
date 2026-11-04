using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyParticipation;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries;

// FN-045-03 Participate in survey
public sealed class GetSurveyParticipationTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    public GetSurveyParticipationTests() { requests.Returns(membership.Reader); }

    private Task<SurveyParticipationDto> Read(GetSurveyParticipationQuery request, CancellationToken ct = default) =>
        new GetSurveyParticipationQueryHandler(requests, store, clock, actor).Handle(request, ct);

    [Fact, UnitCase("FN-045-03", "UTCID06", "N", Pre = "Valid stored state", Input = "GetSurveyParticipation: returns Unsubmitted Questionnaire",
        Return = "Returns Unsubmitted Questionnaire", Exception = "None")]
    public async Task FN045_03_UTCID06_ReturnsUnsubmittedQuestionnaire()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);

        var result = await Read(new(TestData.Tenant, s.SurveyId));

        Assert.False(result.AlreadySubmitted);
        Assert.Single(result.Questions);
    }
}
