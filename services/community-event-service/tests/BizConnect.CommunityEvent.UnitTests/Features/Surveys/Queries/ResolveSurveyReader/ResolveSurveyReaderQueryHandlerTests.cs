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
    public Task ExpiredMembershipIsRefused()
    {
        membership.Reader = membership.Reader with { ActiveMembership = false };
        return Assert.ThrowsAsync<ForbiddenException>(Resolve);
    }

    [Fact]
    public Task AnswerForAnotherCompanyIsDiscarded()
    {
        membership.Reader = membership.Reader with { CompanyId = Guid.NewGuid() };
        return Assert.ThrowsAsync<ExternalDependencyUnavailableException>(Resolve);
    }

    [Fact]
    public Task AnonymousVisitorIsUnauthenticated()
    {
        actor.IsAuthenticated = false;
        return Assert.ThrowsAsync<UnauthenticatedException>(Resolve);
    }
}
