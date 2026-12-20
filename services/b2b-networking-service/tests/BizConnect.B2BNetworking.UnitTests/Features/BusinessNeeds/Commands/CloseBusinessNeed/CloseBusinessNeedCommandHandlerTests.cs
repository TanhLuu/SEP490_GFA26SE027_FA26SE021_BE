using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CloseBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.CloseBusinessNeed;

/// <summary>
/// Closing moves a draft, active or paused post to the terminal CLOSED state. Active posts release their
/// allowance when closed; already paused posts do not release it a second time and closed posts cannot close again.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CloseBusinessNeedCommandHandlerTests
{
    private static readonly BusinessNeedDetails Carton = new("Bán 20 tấn cà phê", "Robusta loại 1", "SELL", ProductCategoryId: TestData.ProductCategoryId);
    private readonly NetworkWorld _w = new();

    private BusinessNeed Seed(BusinessNeedStatus status)
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);
        if (status is BusinessNeedStatus.ACTIVE or BusinessNeedStatus.PAUSED or BusinessNeedStatus.CLOSED)
        {
            need.Activate(0, TestData.T0);
            if (status == BusinessNeedStatus.PAUSED) need.Pause(need.Version, TestData.T0);
            if (status == BusinessNeedStatus.CLOSED) need.Close(need.Version, TestData.T0);
        }
        return need;
    }

    private Task<BusinessNeedView> Close(BusinessNeed need, long? version = null, Guid? company = null) =>
        new CloseBusinessNeedCommandHandler(_w.NeedActions())
            .Handle(new CloseBusinessNeedCommand(company ?? _w.A, need.BusinessNeedId, version ?? need.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ActivePostClosesAndReleasesAllowance()
    {
        var need = Seed(BusinessNeedStatus.ACTIVE);

        var view = await Close(need);

        Assert.Equal(("CLOSED", 2L), (view.Status, view.Version));
        var released = Assert.Single(_w.Benefits.Released);
        Assert.Equal((_w.Tenant, _w.A, "B2B_ACTIVE_BUSINESS_NEED", need.BusinessNeedId.ToString("N")),
            (released.TenantId, released.CompanyId, released.BenefitCode, released.SourceReference));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ClosedPostCannotBeClosedAgain()
    {
        var need = Seed(BusinessNeedStatus.CLOSED);

        await Expect.Failure(() => Close(need), "NEED_TERMINAL_STATE", 400);

        Assert.Equal(BusinessNeedStatus.CLOSED, need.Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OtherOwnerCannotClosePost()
    {
        var need = Seed(BusinessNeedStatus.ACTIVE);

        await Expect.Failure(() => Close(need, company: _w.B), "BUSINESS_NEED_OWNER_REQUIRED", 403);

        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
    }
}
