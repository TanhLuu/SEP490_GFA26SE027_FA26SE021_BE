using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;

namespace BizConnect.CompanyMembership.UnitTests.Domain;

// FN-029-01 Create and update offers
public sealed class MembershipPackagePromotionRulesTests
{

    [Fact, UnitCase("FN-029-01", "UTCID01", "N", Pre = "20 percent offer capped at 5000", Input = "Price 100000",
        Return = "Discount 5000", Exception = "None")]
    public void FN029_01_UTCID01_PercentageDiscountRespectsMonetaryCap()
    {
        var promotion = new MembershipPackagePromotion
        {
            DiscountType = PromotionDiscountType.PERCENT,
            DiscountValue = 20,
            MaxDiscountAmount = 5000
        };

        Assert.Equal(5000, MembershipPackagePromotionRules.Discount(promotion, 100000));
    }

    [Fact, UnitCase("FN-029-01", "UTCID06", "B", Pre = "Promotion valid from yesterday until now", Input = "Evaluate the promotion at its end time",
        Return = "Not running; state ENDED (end time exclusive)", Exception = "None")]
    public void FN029_01_UTCID06_EndBoundaryIsExclusive()
    {
        var promotion = new MembershipPackagePromotion
        {
            StartsAt = TestData.Now.AddDays(-1),
            EndsAt = TestData.Now
        };

        Assert.False(MembershipPackagePromotionRules.Running(promotion, TestData.Now));
        Assert.Equal("ENDED", MembershipPackagePromotionRules.State(promotion, 0, TestData.Now));
    }
}
