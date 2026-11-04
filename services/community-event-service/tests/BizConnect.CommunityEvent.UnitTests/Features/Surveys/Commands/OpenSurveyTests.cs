using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.OpenSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands;

// FN-045-02 Open, close and cancel survey
public sealed class OpenSurveyTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public OpenSurveyTests() { requests.Returns(membership.Reader); }

    private Task<SurveyDto> Open(OpenSurveyCommand request, CancellationToken ct = default) =>
        new OpenSurveyCommandHandler(unit, store, access, clock, membership).Handle(request, ct);

    [Fact, UnitCase("FN-045-02", "UTCID05", "N", Pre = "Valid stored state", Input = "OpenSurvey: persists Lifecycle Transition",
        Return = "Persists Lifecycle Transition", Exception = "None")]
    public async Task FN045_02_UTCID05_PersistsLifecycleTransition()
    {
        var s = store.SeedSurvey(SurveyStatus.DRAFT);

        var result = await Open(new(TestData.Tenant, s.SurveyId));

        Assert.Equal("OPEN", result.Status);
        Assert.Equal(SurveyStatus.OPEN, store.Surveys[0].Status);
        Assert.Equal(1, store.Saves);
        Assert.Single(unit.Messages);
    }
}
