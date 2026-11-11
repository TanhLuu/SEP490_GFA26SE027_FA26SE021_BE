using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Commands;

// FN-029-02 End or delete an offer based on conditions
public sealed class DeletePromotionTests
{
    private readonly MembershipPromotionsWorld _w = new();

    [Fact, UnitCase("FN-029-02", "UTCID01", "N", Pre = "Unused promotion scheduled for the future", Input = "Delete it",
        Return = "Promotion removed", Exception = "None")]
    public async Task FN029_02_UTCID01_DeletesUnusedScheduledPromotion()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package, future: true);

        Assert.True(await new DeletePromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default));
        Assert.Empty(_w.Store.Rows<MembershipPackagePromotion>());
        Assert.Single(_w.Store.Removed);
        Assert.Equal(1, _w.Store.Saves);
    }

}
