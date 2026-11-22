using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

/// <summary>The promotion a business would get on a package now, with the money taken off the current price per purchase kind
/// (null when it does not apply to that kind).</summary>
public sealed record PackagePromotionOffer(Guid PromotionId, string Name, PromotionDiscountType DiscountType, decimal DiscountValue,
    decimal? MaxDiscountAmount, DateTimeOffset EndsAt, int? RemainingRedemptions, decimal? NewPurchaseDiscount, decimal? RenewalDiscount);
