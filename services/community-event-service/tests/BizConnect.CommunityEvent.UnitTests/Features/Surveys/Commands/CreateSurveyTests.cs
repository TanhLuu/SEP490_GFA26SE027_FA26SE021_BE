using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CreateSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands;

// FN-045-01 Create and edit survey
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

    [Fact, UnitCase("FN-045-01", "UTCID02", "N", Pre = "Valid stored state", Input = "CreateSurvey: persists Valid Draft",
        Return = "Persists Valid Draft", Exception = "None")]
    public async Task FN045_01_UTCID02_PersistsValidDraft()
    {
        var result = await Create(new(TestData.Tenant, SurveyData.Request()));

        Assert.Equal("DRAFT", result.Status);
        Assert.Single(result.Questions);
        Assert.Single(store.Surveys);
        Assert.Equal(1, store.Saves);
    }

    [Fact, UnitCase("FN-045-01", "UTCID03", "A", Pre = "Valid stored state", Input = "CreateSurvey: rejects Foreign Audience",
        Return = "No result; mutation is rejected", Exception = "ArgumentException")]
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
