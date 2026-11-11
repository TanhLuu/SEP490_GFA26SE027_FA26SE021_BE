using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.SavePromotion;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Commands;

// FN-029-01 Create and update offers
public sealed class SavePromotionTests
{
    private readonly MembershipPromotionsWorld _w = new();
    private PromotionInput Input(Guid package,decimal discount=10) => new() { PackageId=package,Name="Seasonal offer",DiscountType=PromotionDiscountType.PERCENT,DiscountValue=discount,AppliesToNewPurchase=true,AppliesToRenewal=true,EndsAt=TestData.Now.AddDays(7) };

    private Task<PromotionView> Save(Guid package, Guid? id = null, decimal discount = 10) =>
        new SavePromotionCommandHandler(_w.Actions()).Handle(new(TestData.TenantId, id, Input(package, discount)), default);

    [Fact, UnitCase("FN-029-01", "UTCID02", "N", Pre = "Active package", Input = "Create a 10% promotion running now",
        Return = "Promotion stored with state RUNNING", Exception = "None")]
    public async Task FN029_01_UTCID02_CreatesPromotionWithValidatedTerms()
    {
        var package = TestData.Package(_w.Store);

        var result = await Save(package.PackageId);

        Assert.Equal("RUNNING", result.State);
        Assert.Single(_w.Store.Rows<MembershipPackagePromotion>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-029-01", "UTCID04", "A", Pre = "Promotion already running at 10 percent", Input = "Change discount to 20 percent",
        Return = "Purchased terms retained", Exception = "BusinessException:409")]
    public async Task FN029_01_UTCID04_RunningPromotionTermsCannotBeRepriced()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        await Expect.Failure(() => Save(package.PackageId, row.PromotionId, 20), "PROMOTION_TERMS_LOCKED");
        Assert.Equal(10, _w.Store.Rows<MembershipPackagePromotion>().Single().DiscountValue);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-029-01", "UTCID05", "A", Pre = "A promotion already runs on the package for the next 7 days", Input = "Second promotion on the same package for the same period",
        Return = "No second promotion", Exception = "BusinessException:409 PROMOTION_PERIOD_OVERLAP")]
    public async Task FN029_01_UTCID05_OverlappingPromotionIsRejected()
    {
        var package = TestData.Package(_w.Store);
        await Save(package.PackageId);

        await Expect.Failure(() => Save(package.PackageId), "PROMOTION_PERIOD_OVERLAP");
        Assert.Single(_w.Store.Rows<MembershipPackagePromotion>());
    }

    [Fact, UnitCase("FN-029-01", "UTCID07", "B", Pre = "Percent discount must be greater than 0 and below 100", Input = "Discount exactly 100 percent",
        Return = "No promotion stored", Exception = "BusinessException:400 INVALID_PROMOTION_DISCOUNT")]
    public async Task FN029_01_UTCID07_PercentUpperBoundary()
    {
        var package = TestData.Package(_w.Store);

        await Expect.Failure(() => Save(package.PackageId, discount: 100), "INVALID_PROMOTION_DISCOUNT");
        Assert.Empty(_w.Store.Rows<MembershipPackagePromotion>());
    }
}
