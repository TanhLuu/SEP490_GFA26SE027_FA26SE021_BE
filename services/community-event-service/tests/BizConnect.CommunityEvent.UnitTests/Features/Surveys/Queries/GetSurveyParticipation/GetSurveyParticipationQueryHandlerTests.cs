using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyParticipation;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.GetSurveyParticipation;

/// <summary>Anonymous participation reveals submission status without retrieving individual answers.</summary>
[Trait("Scope", "Core")]
public sealed class GetSurveyParticipationQueryHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly TestRequests requests = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestClock clock = new();

    public GetSurveyParticipationQueryHandlerTests() =>
        requests.Returns(new ContentReaderContext(TestData.Tenant, TestData.Account, TestData.Company, true, true, []));

    private Task<SurveyParticipationDto> Read(Guid survey) =>
        new GetSurveyParticipationQueryHandler(requests, store, clock, actor).Handle(new(TestData.Tenant, survey), default);

    private void Participated(Survey survey) =>
        store.Participations.Add(SurveyParticipationRules.Record(survey.SurveyId, TestData.Company));

    [Trait("Type", "N")]
    [Fact]
    public async Task OpenSurveyShowsQuestionnaire()
    {
        var survey = store.SeedSurvey(SurveyStatus.OPEN);

        var view = await Read(survey.SurveyId);

        Assert.False(view.AlreadySubmitted);
        Assert.Single(view.Questions);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AnonymousAnswersAreNotReadBack()
    {
        var survey = store.SeedSurvey(SurveyStatus.OPEN, anonymous: true);
        Participated(survey);

        var view = await Read(survey.SurveyId);

        Assert.True(view.AlreadySubmitted);
        Assert.Empty(view.Questions);
        Assert.Null(view.MyAnswers);
    }
}
