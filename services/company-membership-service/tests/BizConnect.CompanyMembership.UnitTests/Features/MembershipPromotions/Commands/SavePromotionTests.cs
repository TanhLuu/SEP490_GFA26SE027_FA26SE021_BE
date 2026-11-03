using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.SavePromotion;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Commands;

// FN-029-01 Create and update promotions (AA)
public sealed class SavePromotionTests
{
    private readonly MembershipPromotionsWorld _w = new();
    private PromotionInput Input(Guid package,decimal discount=10) => new() { PackageId=package,Name="Seasonal offer",DiscountType=PromotionDiscountType.PERCENT,DiscountValue=discount,AppliesToNewPurchase=true,AppliesToRenewal=true,EndsAt=TestData.Now.AddDays(7) };

    private Task<PromotionView> Save(Guid package, Guid? id = null, decimal discount = 10) =>
        new SavePromotionCommandHandler(_w.Actions()).Handle(new(TestData.TenantId, id, Input(package, discount)), default);

    [Fact, UnitCase("FN-029-01", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN029_01_UTCID03_CreatesPromotionWithValidatedTerms()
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

    [Fact, UnitCase("FN-029-01", "UTCID05", "A", Pre = "A running offer overlaps the requested period", Input = "Valid request",
        Return = "No ambiguous second promotion", Exception = "BusinessException:409")]
    public async Task FN029_01_UTCID05_OverlappingPromotionIsRejected()
    {
        var package = TestData.Package(_w.Store);
        _w.Seed(package);

        await Expect.Failure(() => Save(package.PackageId), "PROMOTION_PERIOD_OVERLAP");
        Assert.Single(_w.Store.Rows<MembershipPackagePromotion>());
        Assert.Empty(_w.Store.Added);
    }
}
