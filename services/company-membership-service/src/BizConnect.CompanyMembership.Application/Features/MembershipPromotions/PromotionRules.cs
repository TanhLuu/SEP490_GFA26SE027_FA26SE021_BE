using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
public static class PromotionRules
{
    private const decimal MaxMoney = 9999999999999999m;
    private static bool Money(decimal value) => value > 0 && value <= MaxMoney && decimal.Truncate(value) == value;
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

        var discount = MembershipPackagePromotionRules.Discount(new MembershipPackagePromotion { DiscountType = input.DiscountType!.Value, DiscountValue = input.DiscountValue, MaxDiscountAmount = input.MaxDiscountAmount }, price);
        Rules.Require(MembershipPackagePromotionRules.Payable(price - discount), 400, "PROMOTION_PRICE_OUT_OF_RANGE");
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
}
