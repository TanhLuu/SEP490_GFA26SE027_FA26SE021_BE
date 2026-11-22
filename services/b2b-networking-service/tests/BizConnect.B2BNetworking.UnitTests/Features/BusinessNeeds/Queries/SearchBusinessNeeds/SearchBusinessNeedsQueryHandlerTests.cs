using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Queries.SearchBusinessNeeds;

public sealed class SearchBusinessNeedsQueryHandlerTests
{
    private readonly Guid _company = Guid.NewGuid();
    private readonly Guid _tenant = Guid.NewGuid();

    [Fact]
    public async Task SearchReturnsTheStorePost()
    {
        var post = new BusinessNeedView(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Trade need", "Details", "SELL", "ACTIVE", TestData.T0, TestData.T0, 1, [_tenant]);
        var store = new NeedStore { Discoverable = post };

        var result = await new SearchBusinessNeedsQueryHandler(TestActor.Owner(_company), store)
            .Handle(new SearchBusinessNeedsQuery(_tenant), default);

        Assert.Same(post, Assert.Single(result.Items));
    }

    [Fact]
    public async Task SearchRequiresTenant()
    {
        var handler = new SearchBusinessNeedsQueryHandler(TestActor.Owner(_company), new NeedStore());

        var error = await Expect.Failure(() => handler.Handle(new SearchBusinessNeedsQuery(Guid.Empty), default), "INVALID_TENANT");

        Assert.Equal(400, error.Status);
    }
}
