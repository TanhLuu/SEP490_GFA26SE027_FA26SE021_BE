using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CancelSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands;

// FN-045-02 Open, close and cancel survey
public sealed class CancelSurveyTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public CancelSurveyTests() { requests.Returns(membership.Reader); }

    private Task<SurveyDto> Cancel(CancelSurveyCommand request, CancellationToken ct = default) =>
        new CancelSurveyCommandHandler(access, store).Handle(request, ct);

    [Fact, UnitCase("FN-045-02", "UTCID01", "N", Pre = "Valid stored state", Input = "CancelSurvey: persists Lifecycle Transition",
        Return = "Persists Lifecycle Transition", Exception = "None")]
    public async Task FN045_02_UTCID01_PersistsLifecycleTransition()
    {
        var s = store.SeedSurvey(SurveyStatus.DRAFT);

        var result = await Cancel(new(TestData.Tenant, s.SurveyId));

        Assert.Equal("CANCELLED", result.Status);
        Assert.Equal(SurveyStatus.CANCELLED, store.Surveys[0].Status);
        Assert.Equal(1, store.Saves);
    }

    [Fact, UnitCase("FN-045-02", "UTCID02", "A", Pre = "Valid stored state", Input = "CancelSurvey: rejects Invalid State",
        Return = "No result; mutation is rejected", Exception = "SurveyStateException")]
    public async Task FN045_02_UTCID02_RejectsInvalidState()
    {
        var s = store.SeedSurvey(SurveyStatus.CANCELLED);

        await Assert.ThrowsAsync<SurveyStateException>(() => Cancel(new(TestData.Tenant, s.SurveyId)));
        Assert.Equal(0, store.Saves);
        Assert.Empty(unit.Messages);
    }
}
