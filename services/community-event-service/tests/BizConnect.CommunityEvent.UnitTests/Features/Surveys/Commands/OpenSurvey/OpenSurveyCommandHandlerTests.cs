using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.OpenSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands.OpenSurvey;

/// <summary>Opening requires a valid audience and an unchanged survey.</summary>
[Trait("Scope", "Core")]
public sealed class OpenSurveyCommandHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<SurveyDto> Open(OpenSurveyCommand request, CancellationToken ct = default) =>
        new OpenSurveyCommandHandler(unit, store, access, clock, membership).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task PersistsLifecycleTransition()
    {
        var s = store.SeedSurvey(SurveyStatus.DRAFT);

        var result = await Open(new(TestData.Tenant, s.SurveyId));

        Assert.Equal("OPEN", result.Status);
        Assert.Equal(SurveyStatus.OPEN, store.Surveys[0].Status);
        Assert.Equal(1, store.Saves);
        Assert.Single(unit.Messages);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnknownSurveyIsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Open(new(TestData.Tenant, Guid.NewGuid())));
        Assert.Empty(unit.Messages);
    }
}
