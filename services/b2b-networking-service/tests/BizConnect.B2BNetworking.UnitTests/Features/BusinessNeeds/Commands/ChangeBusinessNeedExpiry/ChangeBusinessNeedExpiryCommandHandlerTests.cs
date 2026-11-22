using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ChangeBusinessNeedExpiry;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.ChangeBusinessNeedExpiry;

public sealed class ChangeBusinessNeedExpiryCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private BusinessNeed Active()
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value,
            new("Cần mua 500 thùng carton", "Giao tại Hà Nội", "BUY", ProductCategoryId: TestData.ProductCategoryId), [_w.Tenant], TestData.T0);
        need.Activate(0, TestData.T0);
        _w.Needs.Needs.Add(need);
        return need;
    }

    private Task<BusinessNeedView> Change(Guid id, DateTimeOffset? expiresAt, Guid? company = null) =>
        new ChangeBusinessNeedExpiryCommandHandler(_w.NeedActions()).Handle(new(company ?? _w.A, id, 1, expiresAt), default);

    [Fact]
    public async Task OwnerSetsDisplayDeadline()
    {
        var expires = TestData.T0.AddDays(30);

        var view = await Change(Active().BusinessNeedId, expires);

        Assert.Equal((expires, "ACTIVE"), (view.ExpiresAt, view.Status));
    }

    [Fact]
    public Task OtherCompanyCannotChange()
    {
        var need = Active();
        return Expect.Failure(() => Change(need.BusinessNeedId, TestData.T0.AddDays(30), _w.B), "BUSINESS_NEED_OWNER_REQUIRED");
    }
}
