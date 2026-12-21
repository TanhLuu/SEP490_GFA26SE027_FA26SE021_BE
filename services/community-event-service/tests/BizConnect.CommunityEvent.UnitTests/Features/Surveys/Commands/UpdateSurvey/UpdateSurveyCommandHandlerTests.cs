using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.UpdateSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands.UpdateSurvey;

/// <summary>Edits must respect the draft-only editing rule.</summary>
[Trait("Scope", "Core")]
public sealed class UpdateSurveyCommandHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();

    private Task<SurveyDto> Update(UpdateSurveyCommand request, CancellationToken ct = default) =>
        new UpdateSurveyCommandHandler(store, access, membership).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task UpdatesDraftUnderLock()
    {
        var s = store.SeedSurvey();

        var result = await Update(new(TestData.Tenant, s.SurveyId, SurveyData.Request() with { Title = "Edited" }));

        Assert.Equal("Edited", result.Title);
        Assert.Equal("Edited", store.Surveys[0].Title);
        Assert.Equal(1, store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AnOpenSurveyCannotBeRewrittenAfterMembersCanRespond()
    {
        var survey = store.SeedSurvey(SurveyStatus.OPEN);
        var original = survey.Title;
        var change = SurveyData.Request() with { Title = "Changed after opening" };

        await Assert.ThrowsAsync<Domain.Exceptions.SurveyStateException>(() =>
            Update(new(TestData.Tenant, survey.SurveyId, change)));

        Assert.Equal(original, Assert.Single(store.Surveys).Title);
        Assert.Equal(0, store.Saves);
    }
}
