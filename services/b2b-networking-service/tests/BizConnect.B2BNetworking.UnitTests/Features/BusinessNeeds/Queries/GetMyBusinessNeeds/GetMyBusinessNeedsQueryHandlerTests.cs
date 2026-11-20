using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;

public sealed class GetMyBusinessNeedsQueryHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<PagedResult<BusinessNeedView>> List(GetMyBusinessNeedsQuery query) => new GetMyBusinessNeedsQueryHandler(_w.Actor, _w.Needs).Handle(query, default);

    [Fact]
    public async Task OwnerSeesOwnPosts()
    {
        _w.Needs.Needs.Add(BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, new("Cần mua carton", "Hà Nội", "BUY", ProductCategoryId: TestData.ProductCategoryId), [_w.Tenant], TestData.T0));
        _w.Needs.Needs.Add(BusinessNeedRules.Create(_w.B, Guid.NewGuid(), new("Bán cà phê", "Robusta", "SELL", ProductCategoryId: TestData.ProductCategoryId), [_w.Tenant], TestData.T0));

        var page = await List(new(_w.A, Status: "DRAFT"));

        Assert.Equal(_w.A, Assert.Single(page.Items).CompanyId);
        Assert.Equal("DRAFT", _w.Needs.LastMine!.Status);
    }

    [Fact]
    public Task PageSizeAboveHundredIsRejected() => Assert.ThrowsAsync<RequestFailure>(() => List(new(_w.A, PageSize: 101)));

    [Fact]
    public Task EmptyCategoryFilterIsRejected() => Expect.Failure(() => List(new(_w.A, ProductCategoryId: Guid.Empty)), "INVALID_NEED_SEARCH_FILTER");

    [Fact]
    public Task OtherCompanysPostsAreRefused() => Expect.Failure(() => List(new(_w.B)), "BUSINESS_NEED_OWNER_REQUIRED");
}
