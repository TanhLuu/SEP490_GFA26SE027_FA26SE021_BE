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

}
