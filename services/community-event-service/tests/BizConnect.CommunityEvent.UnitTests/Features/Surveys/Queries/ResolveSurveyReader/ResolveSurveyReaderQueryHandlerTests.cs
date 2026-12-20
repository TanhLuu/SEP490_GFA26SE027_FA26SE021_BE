using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.ResolveSurveyReader;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.ResolveSurveyReader;

/// <summary>An active membership is required to participate in association surveys.</summary>
[Trait("Scope", "Core")]
public sealed class ResolveSurveyReaderQueryHandlerTests
{
    private readonly ContentMembership membership = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };

    private Task<ContentReaderContext> Resolve() =>
        new ResolveSurveyReaderQueryHandler(actor, membership).Handle(new(TestData.Tenant), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ActiveMemberIsReader() => Assert.Equal(TestData.Company, (await Resolve()).CompanyId);

    [Trait("Type", "A")]
    [Fact]
    public async Task ExpiredMembershipIsRefused()
    {
        membership.Reader = membership.Reader with { ActiveMembership = false };
        var error = await Assert.ThrowsAsync<ForbiddenException>(Resolve);
        Assert.Equal("SURVEY_MEMBERSHIP_REQUIRED", error.Code);
    }
}
