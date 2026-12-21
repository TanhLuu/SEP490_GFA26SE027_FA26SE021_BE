using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CreateSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands.CreateSurvey;

/// <summary>Survey creation validates the questionnaire and audience.</summary>
[Trait("Scope", "Core")]
public sealed class CreateSurveyCommandHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };

    private Task<SurveyDto> Create(CreateSurveyCommand request, CancellationToken ct = default) =>
        new CreateSurveyCommandHandler(store, actor, access, clock, membership).Handle(request, ct);

    [Trait("Type", "A")]
    [Fact]
    public async Task ASurveyNeedsAClosingTime()
    {
        var error = await Assert.ThrowsAsync<BizConnect.CommunityEvent.Domain.Exceptions.InputValidationException>(() => Create(new(TestData.Tenant, SurveyData.Request() with { ClosesAt = null })));

        Assert.Equal("SURVEY_CLOSES_AT_REQUIRED", error.Code);
        Assert.Empty(store.Surveys);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsForeignAudience()
    {
        membership.ValidAudience = false;
        var r = SurveyData.Request()with
        {
            Audiences = [new(SurveyAudienceType.MEMBERSHIP_PACKAGE, Guid.NewGuid())]
        };

        await Assert.ThrowsAsync<ArgumentException>(() => Create(new(TestData.Tenant, r)));
        Assert.Empty(store.Surveys);
        Assert.Equal(0, store.Saves);
    }
}
