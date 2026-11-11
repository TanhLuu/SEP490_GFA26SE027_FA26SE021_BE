using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.UpdateSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands;

// FN-045-01 Create and edit surveys
public sealed class UpdateSurveyTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public UpdateSurveyTests() { requests.Returns(membership.Reader); }

    private Task<SurveyDto> Update(UpdateSurveyCommand request, CancellationToken ct = default) =>
        new UpdateSurveyCommandHandler(store, access, membership).Handle(request, ct);

    [Fact, UnitCase("FN-045-01", "UTCID01", "N", Pre = "Survey DRAFT", Input = "Update title to 'Edited'",
        Return = "Draft title updated under lock; saved once", Exception = "None")]
    public async Task FN045_01_UTCID01_UpdatesDraftUnderLock()
    {
        var s = store.SeedSurvey();

        var result = await Update(new(TestData.Tenant, s.SurveyId, SurveyData.Request()with { Title = "Edited" }));

        Assert.Equal("Edited", result.Title);
        Assert.Equal("Edited", store.Surveys[0].Title);
        Assert.Equal(1, store.Saves);
    }
}
