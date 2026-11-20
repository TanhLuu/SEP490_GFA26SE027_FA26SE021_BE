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

    [Fact]
    public Task HiddenPostIsNotFound() => Expect.Failure(() => Get(new(Guid.NewGuid(), TenantId: _w.Tenant)), "BUSINESS_NEED_NOT_FOUND");

    [Fact]
    public Task InactiveCompanyCannotBrowse()
    {
        _w.Needs.CompanyActive = false;
        return Expect.Failure(() => Get(new(Guid.NewGuid(), TenantId: _w.Tenant)), "ACTIVE_COMPANY_PROJECTION_REQUIRED");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ExactlyOneScopeIsRequired(bool both) =>
        Expect.Failure(() => Get(both ? new(Guid.NewGuid(), _w.A, _w.Tenant) : new(Guid.NewGuid())), "INVALID_NEED_QUERY_SCOPE");

    [Fact]
    public Task EmptyAssociationIsRejected() => Expect.Failure(() => Get(new(Guid.NewGuid(), TenantId: Guid.Empty)), "INVALID_TENANT");
}
