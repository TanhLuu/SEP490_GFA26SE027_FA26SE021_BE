using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Queries.SearchBusinessNeeds;

/// <summary>
/// Public association search requires a signed-in company owner whose company is active, validates tenant,
/// category, pagination and filter values, and returns only posts discoverable in the requested association.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SearchBusinessNeedsQueryHandlerTests
{
    private readonly NetworkWorld _w = new();

    private BusinessNeedView Post(Guid tenant) => new(Guid.NewGuid(), _w.B, Guid.NewGuid(), "Trade need", "Details",
        "SELL", "ACTIVE", TestData.T0, TestData.T0, 1, [tenant]);

    private Task<PagedResult<BusinessNeedView>> Search(SearchBusinessNeedsQuery query,
        TestActor? actor = null) =>
        new SearchBusinessNeedsQueryHandler(actor ?? _w.Actor, _w.Needs).Handle(query, default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ActiveOwnerSearchesDiscoverablePostInAssociation()
    {
        var post = Post(_w.Tenant);
        _w.Needs.Discoverable = post;

        var result = await Search(new SearchBusinessNeedsQuery(_w.Tenant));

        Assert.Same(post, Assert.Single(result.Items));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PostOutsideRequestedTenantIsNotReturned()
    {
        _w.Needs.Discoverable = Post(Guid.NewGuid());

        var result = await Search(new SearchBusinessNeedsQuery(_w.Tenant));

        Assert.Empty(result.Items);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonOwnerRoleCannotSearch()
    {
        var actor = TestActor.SuperAdmin();
        actor.CompanyId = _w.A;

        await Expect.Failure(() => Search(new SearchBusinessNeedsQuery(_w.Tenant), actor), "BUSINESS_NEED_OWNER_REQUIRED", 403);
    }
}
