using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CloseSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands;

// FN-045-02 Open, close and cancel survey
public sealed class CloseSurveyTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public CloseSurveyTests() { requests.Returns(membership.Reader); }

    private Task<SurveyDto> Close(CloseSurveyCommand request, CancellationToken ct = default) =>
        new CloseSurveyCommandHandler(access, clock, store).Handle(request, ct);

    [Fact, UnitCase("FN-045-02", "UTCID03", "N", Pre = "Valid stored state", Input = "CloseSurvey: persists Lifecycle Transition",
        Return = "Persists Lifecycle Transition", Exception = "None")]
    public async Task FN045_02_UTCID03_PersistsLifecycleTransition()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);

        var result = await Close(new(TestData.Tenant, s.SurveyId));

        Assert.Equal("CLOSED", result.Status);
        Assert.Equal(SurveyStatus.CLOSED, store.Surveys[0].Status);
        Assert.Equal(1, store.Saves);
    }

    [Fact, UnitCase("FN-045-02", "UTCID04", "A", Pre = "Valid stored state", Input = "CloseSurvey: rejects Invalid State",
        Return = "No result; mutation is rejected", Exception = "SurveyStateException")]
    public async Task FN045_02_UTCID04_RejectsInvalidState()
    {
        var s = store.SeedSurvey(SurveyStatus.CANCELLED);

        await Assert.ThrowsAsync<SurveyStateException>(() => Close(new(TestData.Tenant, s.SurveyId)));
        Assert.Equal(0, store.Saves);
        Assert.Empty(unit.Messages);
    }
}
