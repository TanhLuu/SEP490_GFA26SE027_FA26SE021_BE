using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.UpdateBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.UpdateBusinessNeed;

public sealed class UpdateBusinessNeedCommandHandlerTests
{
    private readonly NetworkWorld _w = new();
    private static readonly BusinessNeedDetails Carton = new("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", ProductCategoryId: TestData.ProductCategoryId);

    private BusinessNeed Draft()
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);
        return need;
    }

    private Task<BusinessNeedView> Update(Guid id, BusinessNeedDetails details, long version = 0, Guid? company = null) =>
        new UpdateBusinessNeedCommandHandler(_w.NeedActions()).Handle(new(company ?? _w.A, id, details, [_w.Tenant], version), default);

    [Fact]
    public async Task OwnerRewritesDraft()
    {
        var need = Draft();

        var view = await Update(need.BusinessNeedId, Carton with { Title = "Cần mua 800 thùng carton" });

        Assert.Equal(("Cần mua 800 thùng carton", "DRAFT"), (view.Title, view.Status));
    }

    [Fact]
    public Task StaleVersionIsConflict() =>
        Expect.Failure(() => Update(Draft().BusinessNeedId, Carton, version: 3), "NEED_VERSION_CONFLICT");

    [Fact]
    public Task UnknownPostIsNotFound() => Expect.Failure(() => Update(Guid.NewGuid(), Carton), "BUSINESS_NEED_NOT_FOUND");

    [Fact]
    public Task OtherCompanyCannotEdit()
    {
        var need = Draft();
        return Expect.Failure(() => Update(need.BusinessNeedId, Carton, company: _w.B), "BUSINESS_NEED_OWNER_REQUIRED");
    }
}
