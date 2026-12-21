using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ChangeBusinessNeedExpiry;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.ChangeBusinessNeedExpiry;

/// <summary>
/// The owner changes the display deadline of an editable, not-yet-ended post. Past deadlines are rejected and
/// removing an already-default active deadline is rejected as an unnecessary extension.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ChangeBusinessNeedExpiryCommandHandlerTests
{
    private static readonly BusinessNeedDetails Carton = new("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", ProductCategoryId: TestData.ProductCategoryId);
    private readonly NetworkWorld _w = new();

    private BusinessNeed Active(DateTimeOffset? expiresAt = null)
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, [_w.Tenant], TestData.T0, expiresAt);
        _w.Needs.Needs.Add(need);
        need.Activate(0, TestData.T0);
        return need;
    }

    private Task<BusinessNeedView> Change(BusinessNeed need, DateTimeOffset? expiresAt, long? version = null, Guid? company = null) =>
        new ChangeBusinessNeedExpiryCommandHandler(_w.NeedActions())
            .Handle(new ChangeBusinessNeedExpiryCommand(company ?? _w.A, need.BusinessNeedId, version ?? need.Version, expiresAt), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerExtendsDisplayDeadline()
    {
        var need = Active();
        var expires = TestData.T0.AddDays(45);

        var view = await Change(need, expires);

        Assert.Equal((expires, "ACTIVE", 2L), (view.ExpiresAt, view.Status, view.Version));
        Assert.Empty(_w.Benefits.ConsumeRequests);
        Assert.Empty(_w.Benefits.Released);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task DeadlineAtOrBeforeNowIsRejected()
    {
        var need = Active();
        var original = need.ExpiresAt;

        await Expect.Failure(() => Change(need, TestData.T0), "INVALID_NEED_EXPIRY", 400);

        Assert.Equal(original, need.ExpiresAt);
        Assert.Equal(1L, need.Version);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ClosedPostExpiryCannotBeChanged()
    {
        var need = Active();
        need.Close(need.Version, TestData.T0);

        await Expect.Failure(() => Change(need, TestData.T0.AddDays(60)), "NEED_TERMINAL_STATE", 400);

        Assert.Equal(BusinessNeedStatus.CLOSED, need.Status);
    }
}
