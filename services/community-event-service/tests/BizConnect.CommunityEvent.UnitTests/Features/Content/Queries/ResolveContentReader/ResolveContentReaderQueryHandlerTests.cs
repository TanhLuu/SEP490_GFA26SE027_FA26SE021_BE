using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ResolveContentReader;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.ResolveContentReader;

public sealed class ResolveContentReaderQueryHandlerTests
{
    private readonly ContentMembership membership = new();

    private Task<ContentReaderContext> Resolve() =>
        new ResolveContentReaderQueryHandler(new TestActor(), membership).Handle(new(TestData.Tenant, TestData.Account), default);

    [Fact]
    public async Task ReturnsMembershipOfReader() => Assert.True((await Resolve()).ActiveMembership);

    [Fact]
    public Task AnswerForAnotherCompanyIsDiscarded()
    {
        membership.Reader = membership.Reader with { CompanyId = Guid.NewGuid() };
        return Assert.ThrowsAsync<ExternalDependencyUnavailableException>(Resolve);
    }

    [Fact]
    public Task AnswerForAnotherAccountIsDiscarded()
    {
        membership.Reader = membership.Reader with { AccountId = Guid.NewGuid() };
        return Assert.ThrowsAsync<ExternalDependencyUnavailableException>(Resolve);
    }

    [Fact]
    public Task OversizedPackageListIsDiscarded()
    {
        membership.Reader = membership.Reader with { MembershipPackageIds = Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid()).ToArray() };
        return Assert.ThrowsAsync<ExternalDependencyUnavailableException>(Resolve);
    }
}
