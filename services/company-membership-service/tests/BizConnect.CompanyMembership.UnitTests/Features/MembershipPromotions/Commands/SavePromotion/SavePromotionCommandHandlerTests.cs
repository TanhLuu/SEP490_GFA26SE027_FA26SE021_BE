using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.SavePromotion;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Commands.SavePromotion;

/// <summary>
/// Promotion terms and periods must be valid and non-overlapping. A running promotion cannot be repriced.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SavePromotionCommandHandlerTests
{
    private readonly MembershipPromotionsWorld _w = new();
    private PromotionInput Input(Guid package, decimal discount = 10) => new()
    {
        PackageId = package,
        Name = "Seasonal offer",
        DiscountType = PromotionDiscountType.PERCENT,
        DiscountValue = discount,
        AppliesToNewPurchase = true,
        AppliesToRenewal = true,
        EndsAt = TestData.Now.AddDays(7)
    };

    private Task<PromotionView> Save(Guid package, Guid? id = null, decimal discount = 10) =>
        new SavePromotionCommandHandler(_w.Actions()).Handle(new(TestData.TenantId, id, Input(package, discount)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task CreatesPromotionWithValidatedTerms()
    {
        var package = TestData.Package(_w.Store);

        var result = await Save(package.PackageId);

        Assert.Equal("RUNNING", result.State);
        Assert.Single(_w.Store.Rows<MembershipPackagePromotion>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RunningPromotionTermsCannotBeRepriced()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        await Expect.Failure(() => Save(package.PackageId, row.PromotionId, 20), "PROMOTION_TERMS_LOCKED");
        Assert.Equal(10, _w.Store.Rows<MembershipPackagePromotion>().Single().DiscountValue);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OverlappingPromotionIsRejected()
    {
        var package = TestData.Package(_w.Store);
        await Save(package.PackageId);

        await Expect.Failure(() => Save(package.PackageId), "PROMOTION_PERIOD_OVERLAP");
        Assert.Single(_w.Store.Rows<MembershipPackagePromotion>());
    }
}
