using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.SubmitSurveyResponse;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands;

// FN-045-03 Participate in survey
public sealed class SubmitSurveyResponseTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    public SubmitSurveyResponseTests() { requests.Returns(membership.Reader); }

    private Task<SurveySubmissionReceipt> Submit(SubmitSurveyResponseCommand request, CancellationToken ct = default) =>
        new SubmitSurveyResponseCommandHandler(requests, store, clock, actor).Handle(request, ct);

    [Fact, UnitCase("FN-045-03", "UTCID01", "N", Pre = "Valid stored state", Input = "SubmitSurveyResponse: submits Anonymous Response Once Per Company",
        Return = "Submits Anonymous Response Once Per Company", Exception = "None")]
    public async Task FN045_03_UTCID01_SubmitsAnonymousResponseOncePerCompany()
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

    [Fact, UnitCase("FN-045-03", "UTCID02", "A", Pre = "Valid stored state", Input = "SubmitSurveyResponse: rejects Ineligible Reader",
        Return = "No result; mutation is rejected", Exception = "ForbiddenException")]
    public async Task FN045_03_UTCID02_RejectsIneligibleReader()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        requests.Returns(membership.Reader with { ActiveMembership = false });

        await Assert.ThrowsAsync<ForbiddenException>(() => Submit(new(TestData.Tenant, s.SurveyId, new([]))));
        Assert.Empty(store.Responses);
        Assert.Empty(store.Participations);
        Assert.Equal(0, store.Saves);
    }

    [Fact, UnitCase("FN-045-03", "UTCID03", "A", Pre = "Valid stored state", Input = "SubmitSurveyResponse: rejects Missing Required Answer",
        Return = "No result; mutation is rejected", Exception = "ArgumentException")]
    public async Task FN045_03_UTCID03_RejectsMissingRequiredAnswer()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);

        await Assert.ThrowsAsync<ArgumentException>(() => Submit(new(TestData.Tenant, s.SurveyId, new([]))));
        Assert.Empty(store.Responses);
        Assert.Empty(store.Participations);
    }

    [Fact, UnitCase("FN-045-03", "UTCID04", "B", Pre = "Valid stored state", Input = "SubmitSurveyResponse: rejects At Closing Boundary",
        Return = "No result; mutation is rejected", Exception = "SurveyStateException")]
    public async Task FN045_03_UTCID04_RejectsAtClosingBoundary()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        clock.Now = s.ClosesAt!.Value;

        await Assert.ThrowsAsync<SurveyStateException>(() => Submit(new(TestData.Tenant, s.SurveyId, new([]))));
        Assert.Empty(store.Responses);
        Assert.Equal(0, store.Saves);
    }
}
