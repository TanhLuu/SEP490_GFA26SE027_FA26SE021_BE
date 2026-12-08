using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.DeleteBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.DeleteBusinessNeed;
/// <summary>Only a draft can be deleted; a published post is closed instead.</summary>
public sealed class DeleteBusinessNeedCommandHandlerTests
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

    [Fact]
    public async Task DraftIsDeleted()
    {
        var need = Seed(BusinessNeedStatus.DRAFT);

        await Delete(need.BusinessNeedId);

        Assert.Empty(_w.Needs.Needs);
    }
}
