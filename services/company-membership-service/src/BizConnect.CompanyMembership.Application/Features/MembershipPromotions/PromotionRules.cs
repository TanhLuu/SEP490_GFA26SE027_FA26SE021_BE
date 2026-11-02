using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
public static class PromotionRules
{
    private const decimal MaxMoney = 9999999999999999m;
    private static bool Money(decimal value) => value > 0 && value <= MaxMoney && decimal.Truncate(value) == value;
    /// <summary>The amount range PayOS accepts for one checkout (VND).</summary>
    public const decimal MinPayable = 1_000m, MaxPayable = 50_000_000m;
    public static bool Payable(decimal amount) => amount is >= MinPayable and <= MaxPayable && decimal.Truncate(amount) == amount;
    /// <summary>Money taken off <paramref name = "price"/>; whole currency units, never the full price (a purchase always pays something).</summary>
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
    /// <summary>Validates the discount terms against the package's current price.</summary>
    public static void Terms(PromotionInput input, decimal price)
    {
        Rules.Require(input.DiscountType is { } type && Enum.IsDefined(type), 400, "INVALID_PROMOTION_DISCOUNT");
        if (input.DiscountType == PromotionDiscountType.PERCENT)
            Rules.Require(input.DiscountValue > 0 && input.DiscountValue < 100 && decimal.Round(input.DiscountValue, 2) == input.DiscountValue && (input.MaxDiscountAmount is null || Money(input.MaxDiscountAmount.Value)), 400, "INVALID_PROMOTION_DISCOUNT");
        else
        {
            Rules.Require(Money(input.DiscountValue) && input.MaxDiscountAmount is null, 400, "INVALID_PROMOTION_DISCOUNT");
            Rules.Require(input.DiscountValue < price, 400, "PROMOTION_DISCOUNT_EXCEEDS_PRICE");
        }

        var discount = Discount(new MembershipPackagePromotion { DiscountType = input.DiscountType!.Value, DiscountValue = input.DiscountValue, MaxDiscountAmount = input.MaxDiscountAmount }, price);
        Rules.Require(Payable(price - discount), 400, "PROMOTION_PRICE_OUT_OF_RANGE");
        Rules.Require(input.AppliesToNewPurchase || input.AppliesToRenewal, 400, "PROMOTION_PURCHASE_KIND_REQUIRED");
        Rules.Require(input.RedemptionLimit is null or (>= 1 and <= 1_000_000), 400, "INVALID_PROMOTION_LIMIT");
    }

    public static string Name(string? name)
    {
        var value = name?.Trim() ?? "";
        Rules.Require(value.Length is >= 1 and <= 150, 400, "INVALID_PROMOTION_NAME");
        return value;
    }

    public static void Period(DateTimeOffset startsAt, DateTimeOffset endsAt, DateTimeOffset now) => Rules.Require(endsAt > startsAt && endsAt > now, 400, "INVALID_PROMOTION_PERIOD");
    /// <summary>One promotion per package at any moment, so a purchase never has to choose between two.</summary>
    public static bool Overlaps(MembershipPackagePromotion other, DateTimeOffset startsAt, DateTimeOffset endsAt) => other.StartsAt < endsAt && startsAt < EffectiveEnd(other);
}
