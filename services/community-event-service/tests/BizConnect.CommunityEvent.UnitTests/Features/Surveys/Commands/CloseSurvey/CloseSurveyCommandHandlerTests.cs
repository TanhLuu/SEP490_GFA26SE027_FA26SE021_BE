using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CloseSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands.CloseSurvey;

/// <summary>Early closure is allowed only after the survey has started.</summary>
[Trait("Scope", "Core")]
public sealed class CloseSurveyCommandHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<SurveyDto> Close(CloseSurveyCommand request, CancellationToken ct = default) =>
        new CloseSurveyCommandHandler(access, clock, store).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task PersistsLifecycleTransition()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);

        var result = await Close(new(TestData.Tenant, s.SurveyId));

        Assert.Equal("CLOSED", result.Status);
        Assert.Equal(SurveyStatus.CLOSED, store.Surveys[0].Status);
        Assert.Equal(1, store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ASurveyThatHasNotStartedIsCancelledNotClosed()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        (s.OpensAt, s.ClosesAt) = (clock.Now.AddHours(1), clock.Now.AddDays(2));

        var failure = await Assert.ThrowsAsync<SurveyStateException>(() => Close(new(TestData.Tenant, s.SurveyId)));

        Assert.Equal(("SURVEY_NOT_STARTED", SurveyStatus.OPEN), (failure.Code, store.Surveys[0].Status));
    }
}
