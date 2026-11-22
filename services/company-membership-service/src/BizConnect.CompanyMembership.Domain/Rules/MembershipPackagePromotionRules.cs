using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class MembershipPackagePromotionRules
{
    /// <summary>The amount range PayOS accepts for one checkout (VND).</summary>
    public const decimal MinPayable = 1_000m, MaxPayable = 50_000_000m;

    public static bool Payable(decimal amount) => amount is >= MinPayable and <= MaxPayable && decimal.Truncate(amount) == amount;

    /// <summary>Money taken off <paramref name="price"/>; whole currency units, never the full price (a purchase always pays something).</summary>
    public static decimal Discount(MembershipPackagePromotion promotion, decimal price)
    {
        var amount = promotion.DiscountType == PromotionDiscountType.PERCENT ? decimal.Round(price * promotion.DiscountValue / 100m, 0, MidpointRounding.AwayFromZero) : promotion.DiscountValue;
        if (promotion.MaxDiscountAmount is { } cap)
            amount = Math.Min(amount, cap);
        return amount > 0 && amount < price ? amount : 0;
    }

    public static bool AppliesTo(MembershipPackagePromotion promotion, PackagePurchaseKind kind) => kind == PackagePurchaseKind.RENEWAL ? promotion.AppliesToRenewal : promotion.AppliesToNewPurchase;
    public static DateTimeOffset EffectiveEnd(MembershipPackagePromotion promotion) => promotion.EndedAt is { } ended && ended < promotion.EndsAt ? ended : promotion.EndsAt;
    public static bool Running(MembershipPackagePromotion promotion, DateTimeOffset now) => promotion.StartsAt <= now && now < EffectiveEnd(promotion);
    public static string State(MembershipPackagePromotion promotion, int redemptions, DateTimeOffset now) => now >= EffectiveEnd(promotion) ? "ENDED" : promotion.StartsAt > now ? "SCHEDULED" : promotion.RedemptionLimit is { } limit && redemptions >= limit ? "FULL" : "RUNNING";

    /// <summary>One promotion per package at any moment, so a purchase never has to choose between two.</summary>
    public static bool Overlaps(MembershipPackagePromotion other, DateTimeOffset startsAt, DateTimeOffset endsAt) => other.StartsAt < endsAt && startsAt < EffectiveEnd(other);
}
