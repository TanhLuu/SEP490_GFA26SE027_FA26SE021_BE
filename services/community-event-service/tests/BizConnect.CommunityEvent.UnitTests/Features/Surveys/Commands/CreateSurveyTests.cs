using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CreateSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands;

// FN-045-01 Create and edit surveys
public sealed class CreateSurveyTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    public CreateSurveyTests() { requests.Returns(membership.Reader); }

    private Task<SurveyDto> Create(CreateSurveyCommand request, CancellationToken ct = default) =>
        new CreateSurveyCommandHandler(store, actor, access, clock, membership).Handle(request, ct);

    [Fact, UnitCase("FN-045-01", "UTCID03", "A", Pre = "Audience package does not belong to the association", Input = "Create survey targeting that package",
        Return = "No survey stored", Exception = "ArgumentException")]
    public async Task FN045_01_UTCID03_RejectsForeignAudience()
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
