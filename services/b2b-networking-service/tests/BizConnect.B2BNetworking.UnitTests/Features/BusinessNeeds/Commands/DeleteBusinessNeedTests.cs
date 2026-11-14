using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.DeleteBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands;

// FN-033-04 Delete a draft post
/// <summary>Only a draft can be deleted; a published post is closed instead.</summary>
public sealed class DeleteBusinessNeedTests
{
    private readonly NetworkWorld _w = new();

    private BusinessNeed Seed(BusinessNeedStatus status, BusinessNeedTradeDetails? trade = null)
    {
        var details = new BusinessNeedDetails("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", trade,
            TestData.ProductCategoryId);
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, details, [_w.Tenant], TestData.T0.AddDays(-30));
        need.Status = status;
        _w.Needs.Needs.Add(need);
        return need;
    }

    private Task Delete(Guid id, long version = 0) =>
        new DeleteBusinessNeedCommandHandler(_w.Actor, _w.Needs, _w.Work).Handle(new(_w.A, id, version), default);

    [Fact, UnitCase("FN-033-04", "UTCID01", "N", Pre = "Own DRAFT post at version 0", Input = "Delete with version 0",
        Return = "Post removed with its association scopes")]
    public async Task FN033_04_UTCID01_DraftIsDeleted()
    {
        var need = Seed(BusinessNeedStatus.DRAFT);

        await Delete(need.BusinessNeedId);

        Assert.Empty(_w.Needs.Needs);
    }

    [Fact, UnitCase("FN-033-04", "UTCID02", "A", Pre = "Own ACTIVE post, then own CLOSED post", Input = "Delete with version 0",
        Return = "Post kept", Exception = "BusinessNeedRuleViolation INVALID_NEED_TRANSITION")]
    public async Task FN033_04_UTCID02_PublishedPostIsNotDeleted()
    {
        foreach (var status in new[] { BusinessNeedStatus.ACTIVE, BusinessNeedStatus.CLOSED })
        {
            var need = Seed(status);

            await Expect.Failure(() => Delete(need.BusinessNeedId), "INVALID_NEED_TRANSITION");
            Assert.Contains(need, _w.Needs.Needs);
        }
    }

    [Fact]
    public async Task A_stale_version_is_not_deleted()
    {
        var need = Seed(BusinessNeedStatus.DRAFT);

        await Assert.ThrowsAnyAsync<Exception>(() => Delete(need.BusinessNeedId, version: 5));
        Assert.Single(_w.Needs.Needs);
    }
}
