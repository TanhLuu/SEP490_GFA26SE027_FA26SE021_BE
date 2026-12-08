using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetBusinessNeed;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Queries.GetBusinessNeed;

public sealed class GetBusinessNeedQueryHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<BusinessNeedView> Get(GetBusinessNeedQuery query) => new GetBusinessNeedQueryHandler(_w.Actor, _w.Needs).Handle(query, default);

    [Fact]
    public async Task OwnerReadsOwnDraft()
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, new("Cần mua carton", "Hà Nội", "BUY", ProductCategoryId: TestData.ProductCategoryId), [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);

        Assert.Equal("DRAFT", (await Get(new(need.BusinessNeedId, OwnerCompanyId: _w.A))).Status);
    }

    [Fact]
    public async Task MemberReadsDiscoverablePostOfAssociation()
    {
        _w.Needs.Discoverable = new(Guid.NewGuid(), _w.B, Guid.NewGuid(), "Bán cà phê", "Robusta", "SELL", "ACTIVE", TestData.T0, TestData.T0, 1, [_w.Tenant]);

        Assert.Equal(_w.B, (await Get(new(_w.Needs.Discoverable.BusinessNeedId, TenantId: _w.Tenant))).CompanyId);
    }
}
