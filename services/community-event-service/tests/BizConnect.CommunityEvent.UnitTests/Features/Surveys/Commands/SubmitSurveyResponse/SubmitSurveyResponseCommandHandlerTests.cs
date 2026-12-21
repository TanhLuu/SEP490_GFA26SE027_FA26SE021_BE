using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.SubmitSurveyResponse;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands.SubmitSurveyResponse;

/// <summary>A company in the audience can submit once, including for an anonymous survey.</summary>
[Trait("Scope", "Core")]
public sealed class SubmitSurveyResponseCommandHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    public SubmitSurveyResponseCommandHandlerTests() { requests.Returns(membership.Reader); }

    private Task<SurveySubmissionReceipt> Submit(SubmitSurveyResponseCommand request, CancellationToken ct = default) =>
        new SubmitSurveyResponseCommandHandler(requests, store, clock, actor).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task SubmitsAnonymousResponseOncePerCompany()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN, true);
        var q = s.Questions.Single();
        var h = new SubmitSurveyResponseCommandHandler(requests, store, clock, actor);

        var first = await h.Handle(new(TestData.Tenant, s.SurveyId, new([new(q.QuestionId, TextValue: "Useful")])), default);
        var second = await h.Handle(new(TestData.Tenant, s.SurveyId, new([new(q.QuestionId, TextValue: "Again")])), default);

        Assert.NotNull(first.ResponseId);
        Assert.True(second.AlreadySubmitted);
        Assert.Null(second.ResponseId);
        var response = Assert.Single(store.Responses);

        Assert.Null(response.AccountId);
        Assert.Null(response.CompanyId);
        Assert.Single(store.Participations);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsIneligibleReader()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        requests.Returns(membership.Reader with { ActiveMembership = false });

        var error = await Assert.ThrowsAsync<ForbiddenException>(() => Submit(new(TestData.Tenant, s.SurveyId, new([]))));
        Assert.Equal("SURVEY_NOT_IN_AUDIENCE", error.Code);
        Assert.Empty(store.Responses);
        Assert.Empty(store.Participations);
        Assert.Equal(0, store.Saves);
    }
}
