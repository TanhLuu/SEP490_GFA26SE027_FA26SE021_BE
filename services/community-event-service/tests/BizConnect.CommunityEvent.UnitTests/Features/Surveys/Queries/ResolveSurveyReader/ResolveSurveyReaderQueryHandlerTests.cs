using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.ResolveSurveyReader;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.ResolveSurveyReader;

public sealed class ResolveSurveyReaderQueryHandlerTests
{
    private readonly ContentMembership membership = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };

    private Task<ContentReaderContext> Resolve() =>
        new ResolveSurveyReaderQueryHandler(actor, membership).Handle(new(TestData.Tenant), default);

    [Fact]
    public async Task ActiveMemberIsReader() => Assert.Equal(TestData.Company, (await Resolve()).CompanyId);

    [Fact]
    public async Task ExpiredMembershipIsRefused()
    {
        membership.Reader = membership.Reader with { ActiveMembership = false };
        var error = await Assert.ThrowsAsync<ForbiddenException>(Resolve);
        Assert.Equal("SURVEY_MEMBERSHIP_REQUIRED", error.Code);
    }
}
