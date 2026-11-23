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

    [Fact]
    public async Task OpenSurveyShowsQuestionnaire()
    {
        var survey = store.SeedSurvey(SurveyStatus.OPEN);

        var view = await Read(survey.SurveyId);

        Assert.False(view.AlreadySubmitted);
        Assert.Single(view.Questions);
    }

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

    [Fact]
    public async Task CancelledSurveyShowsOnlyItsStatus()
    {
        var survey = store.SeedSurvey(SurveyStatus.CANCELLED);

        var view = await Read(survey.SurveyId);

        Assert.Equal("CANCELLED", view.Status);
        Assert.Empty(view.Questions);
    }

    [Fact]
    public async Task ClosedSurveyNotAnsweredShowsOnlyItsStatus()
    {
        var view = await Read(store.SeedSurvey(SurveyStatus.CLOSED).SurveyId);

        Assert.Equal("CLOSED", view.Status);
        Assert.False(view.AlreadySubmitted);
        Assert.Empty(view.Questions);
    }

    [Fact]
    public Task DraftIsNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Read(store.SeedSurvey().SurveyId));

    [Fact]
    public Task MemberOutsideAudienceIsRefused()
    {
        requests.Returns(new ContentReaderContext(TestData.Tenant, TestData.Account, TestData.Company, true, false, []));
        return Assert.ThrowsAsync<ForbiddenException>(() => Read(store.SeedSurvey(SurveyStatus.OPEN).SurveyId));
    }

    [Fact]
    public Task AssociationAdministratorWithoutRespondPermissionIsRefused()
    {
        actor.Role = "ASSOCIATION_ADMIN";
        return Assert.ThrowsAsync<ForbiddenException>(() => Read(store.SeedSurvey(SurveyStatus.OPEN).SurveyId));
    }
}
