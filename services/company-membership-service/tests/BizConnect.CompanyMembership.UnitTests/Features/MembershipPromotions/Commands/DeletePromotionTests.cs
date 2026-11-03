using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Commands;

// FN-029-02 End or delete a promotion
public sealed class DeletePromotionTests
{
    private readonly MembershipPromotionsWorld _w = new();

    [Fact, UnitCase("FN-029-02", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN029_02_UTCID01_DeletesUnusedScheduledPromotion()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package, future: true);

        Assert.True(await new DeletePromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default));
        Assert.Empty(_w.Store.Rows<MembershipPackagePromotion>());
        Assert.Single(_w.Store.Removed);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-029-02", "UTCID02", "A", Pre = "Promotion already started", Input = "Valid request",
        Return = "Historical terms retained", Exception = "BusinessException:409")]
    public async Task FN029_02_UTCID02_RunningPromotionCannotBeDeleted()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        await Expect.Failure(() => new DeletePromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default), "PROMOTION_ALREADY_STARTED");
        Assert.Single(_w.Store.Rows<MembershipPackagePromotion>());
        Assert.Empty(_w.Store.Removed);
    }
}
