using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Queries.GetBusinessNeed;

/// <summary>
/// A post is readable either as an owned post (including drafts) or as an association-discoverable post of
/// another active company; mixing the two scopes, using an empty tenant or an inactive caller company is rejected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetBusinessNeedQueryHandlerTests
{
    private static readonly BusinessNeedDetails Carton = new("Cần mua carton", "Hà Nội", "BUY", ProductCategoryId: TestData.ProductCategoryId);
    private readonly NetworkWorld _w = new();

    private BusinessNeed OwnDraft()
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);
        return need;
    }

    private BusinessNeedView Discoverable(Guid? tenant = null) => new(Guid.NewGuid(), _w.B, Guid.NewGuid(),
        "Bán cà phê", "Robusta", "SELL", "ACTIVE", TestData.T0, TestData.T0, 1, [tenant ?? _w.Tenant]);

    private Task<BusinessNeedView> Get(GetBusinessNeedQuery query, TestActor? actor = null) =>
        new GetBusinessNeedQueryHandler(actor ?? _w.Actor, _w.Needs).Handle(query, default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerReadsOwnDraft()
    {
        var need = OwnDraft();

        var view = await Get(new(need.BusinessNeedId, OwnerCompanyId: _w.A));

        Assert.Equal((need.BusinessNeedId, "DRAFT"), (view.BusinessNeedId, view.Status));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AssociationMemberReadsDiscoverablePostOfAnotherCompany()
    {
        _w.Needs.Discoverable = Discoverable();

        var view = await Get(new(_w.Needs.Discoverable.BusinessNeedId, TenantId: _w.Tenant));

        Assert.Equal(_w.B, view.CompanyId);
        Assert.Equal([_w.Tenant], view.AssociationScopeTenantIds);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PostOutsideRequestedTenantIsNotDiscoverable()
    {
        _w.Needs.Discoverable = Discoverable(Guid.NewGuid());

        await Expect.Failure(() => Get(new(_w.Needs.Discoverable.BusinessNeedId, TenantId: _w.Tenant)), "BUSINESS_NEED_NOT_FOUND", 404);
    }
}
