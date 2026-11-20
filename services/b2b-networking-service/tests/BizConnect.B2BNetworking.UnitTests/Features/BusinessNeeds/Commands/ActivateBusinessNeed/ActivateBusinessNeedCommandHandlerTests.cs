using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ActivateBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CreateBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.PauseBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.ActivateBusinessNeed;

public sealed class ActivateBusinessNeedCommandHandlerTests
{
    private readonly NetworkWorld _w = new();
    private static readonly BusinessNeedDetails Carton = new("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", ProductCategoryId: TestData.ProductCategoryId);

    private Task<BusinessNeedView> Create() => Create(Carton);
    private Task<BusinessNeedView> Create(BusinessNeedDetails? details) =>
        new CreateBusinessNeedCommandHandler(_w.Actor, _w.Needs, _w.Work, _w.Clock).Handle(new CreateBusinessNeedCommand(_w.A, details ?? Carton, [_w.Tenant]), default);

    private BusinessNeed Draft()
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);
        return need;
    }

    private Task<BusinessNeedView> Activate(Guid id) =>
        new ActivateBusinessNeedCommandHandler(_w.NeedActions()).Handle(new ActivateBusinessNeedCommand(_w.A, id, 0), default);

    [Fact]
    public async Task QuotaLimitsActivePosts()
    {
        var need = Draft();
        _w.Benefits.Allowed = false;

        await Expect.Failure(() => Activate(need.BusinessNeedId), "MEMBERSHIP_BENEFIT_LIMIT_REACHED");
        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);
    }

    [Fact]
    public Task UnknownPost() => Expect.Failure(() => Activate(Guid.NewGuid()), "BUSINESS_NEED_NOT_FOUND");
}
