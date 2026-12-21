using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.PauseBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.PauseBusinessNeed;

/// <summary>
/// Only an active, not-ended post can be paused. Pausing releases the allowance consumed by the post's
/// association scopes and leaves non-active or stale posts untouched.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PauseBusinessNeedCommandHandlerTests
{
    private static readonly BusinessNeedDetails Carton = new("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", ProductCategoryId: TestData.ProductCategoryId);
    private readonly NetworkWorld _w = new();

    private BusinessNeed Seed(BusinessNeedStatus status = BusinessNeedStatus.ACTIVE, bool expired = false)
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);
        if (status is BusinessNeedStatus.ACTIVE or BusinessNeedStatus.PAUSED or BusinessNeedStatus.CLOSED)
        {
            need.Activate(0, TestData.T0);
            if (status == BusinessNeedStatus.PAUSED) need.Pause(need.Version, TestData.T0);
            if (status == BusinessNeedStatus.CLOSED) need.Close(need.Version, TestData.T0);
        }
        if (expired) need.ExpiresAt = TestData.T0.AddSeconds(-1);
        return need;
    }

    private Task<BusinessNeedView> Pause(BusinessNeed need, long? version = null, Guid? company = null) =>
        new PauseBusinessNeedCommandHandler(_w.NeedActions())
            .Handle(new PauseBusinessNeedCommand(company ?? _w.A, need.BusinessNeedId, version ?? need.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ActivePostPausesAndReleasesConsumedAllowance()
    {
        var need = Seed();

        var view = await Pause(need);

        Assert.Equal(("PAUSED", 2L), (view.Status, view.Version));
        var released = Assert.Single(_w.Benefits.Released);
        Assert.Equal((_w.Tenant, _w.A, "B2B_ACTIVE_BUSINESS_NEED", need.BusinessNeedId.ToString("N")),
            (released.TenantId, released.CompanyId, released.BenefitCode, released.SourceReference));
        Assert.StartsWith("need-release:", released.IdempotencyKey);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DraftCannotBePaused()
    {
        var need = Seed(BusinessNeedStatus.DRAFT);

        await Expect.Failure(() => Pause(need), "INVALID_NEED_TRANSITION", 400);

        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);
        Assert.Empty(_w.Benefits.Released);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EndedDisplayCannotBePaused()
    {
        var need = Seed(expired: true);

        await Expect.Failure(() => Pause(need), "NEED_DISPLAY_ENDED", 409);

        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
        Assert.Empty(_w.Benefits.Released);
    }
}
