using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.DeleteBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.DeleteBusinessNeed;

/// <summary>
/// Only a draft can be physically deleted by its owner with the current version. Published, stale, missing
/// or foreign-company posts remain untouched.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DeleteBusinessNeedCommandHandlerTests
{
    private static readonly BusinessNeedDetails Carton = new("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", ProductCategoryId: TestData.ProductCategoryId);
    private readonly NetworkWorld _w = new();

    private BusinessNeed Seed(BusinessNeedStatus status = BusinessNeedStatus.DRAFT)
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);
        if (status == BusinessNeedStatus.ACTIVE) need.Activate(0, TestData.T0);
        else need.Status = status;
        return need;
    }

    private Task Delete(BusinessNeed need, long? version = null, Guid? company = null) =>
        new DeleteBusinessNeedCommandHandler(_w.Actor, _w.Needs, _w.Work)
            .Handle(new DeleteBusinessNeedCommand(company ?? _w.A, need.BusinessNeedId, version ?? need.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task DraftIsDeleted()
    {
        var need = Seed();

        await Delete(need);

        Assert.Empty(_w.Needs.Needs);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ActivePostCannotBeDeleted()
    {
        var need = Seed(BusinessNeedStatus.ACTIVE);

        await Expect.Failure(() => Delete(need), "INVALID_NEED_TRANSITION", 400);

        Assert.Single(_w.Needs.Needs);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OtherOwnerCannotDeletePost()
    {
        var need = Seed();

        await Expect.Failure(() => Delete(need, company: _w.B), "BUSINESS_NEED_OWNER_REQUIRED", 403);

        Assert.Single(_w.Needs.Needs);
    }
}
