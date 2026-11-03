using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.UpdateSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands;

// FN-045-01 Create and edit survey
public sealed class UpdateSurveyTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public UpdateSurveyTests() { requests.Returns(membership.Reader); }

    private Task<SurveyDto> Update(UpdateSurveyCommand request, CancellationToken ct = default) =>
        new UpdateSurveyCommandHandler(store, access, membership).Handle(request, ct);

    [Fact, UnitCase("FN-045-01", "UTCID04", "N", Pre = "Valid stored state", Input = "UpdateSurvey: updates Draft Under Lock",
        Return = "Updates Draft Under Lock", Exception = "None")]
    public async Task FN045_01_UTCID04_UpdatesDraftUnderLock()
    {
        var s = store.SeedSurvey();

        var result = await Update(new(TestData.Tenant, s.SurveyId, SurveyData.Request()with { Title = "Edited" }));

        Assert.Equal("Edited", result.Title);
        Assert.Equal("Edited", store.Surveys[0].Title);
        Assert.Equal(1, store.Saves);
    }

    [Fact, UnitCase("FN-045-01", "UTCID05", "A", Pre = "Valid stored state", Input = "UpdateSurvey: does Not Persist Failed Preflight",
        Return = "No result; mutation is rejected", Exception = "ArgumentException")]
    public async Task FN045_01_UTCID05_DoesNotPersistFailedPreflight()
    {
        var s = store.SeedSurvey();
        membership.ValidAudience = false;

        await Assert.ThrowsAsync<ArgumentException>(() => Update(new(TestData.Tenant, s.SurveyId, SurveyData.Request()with { Title = "Edited", Audiences = [new(SurveyAudienceType.MEMBERSHIP_PACKAGE, Guid.NewGuid())] })));
        Assert.Equal("Member survey", store.Surveys[0].Title);
        Assert.Equal(0, store.Saves);
    }
}
