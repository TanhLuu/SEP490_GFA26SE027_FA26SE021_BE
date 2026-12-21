using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Commands.DeletePromotion;

/// <summary>
/// Only an unused promotion that has not started may be deleted.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DeletePromotionCommandHandlerTests
{
    private readonly MembershipPromotionsWorld _w = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task DeletesUnusedScheduledPromotion()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package, future: true);

        Assert.True(await new DeletePromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default));
        Assert.Empty(_w.Store.Rows<MembershipPackagePromotion>());
        Assert.Single(_w.Store.Removed);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StartedPromotionCannotBeDeleted()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        await Expect.Failure(() =>
            new DeletePromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default),
            "PROMOTION_ALREADY_STARTED", 409);
        Assert.Single(_w.Store.Rows<MembershipPackagePromotion>());
        Assert.Empty(_w.Store.Removed);
        Assert.Equal(0, _w.Store.Saves);
    }
}
