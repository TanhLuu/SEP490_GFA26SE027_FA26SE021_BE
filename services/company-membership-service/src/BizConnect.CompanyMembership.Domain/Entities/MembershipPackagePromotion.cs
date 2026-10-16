using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

/// <summary>A time-boxed price reduction an association sets on one of its membership packages.</summary>
/// <remarks>It lowers the package fee of purchases made while it runs; the amount taken off is frozen on each purchase
/// and its invoice, so ending or extending the promotion never changes what was already billed.</remarks>
public sealed class MembershipPackagePromotion
{
    public Guid PromotionId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PackageId { get; set; }
    public string Name { get; set; } = "";
    public PromotionDiscountType DiscountType { get; set; }
    /// <summary>Percent off (PERCENT) or money off (AMOUNT).</summary>
    public decimal DiscountValue { get; set; }
    /// <summary>Optional ceiling of a PERCENT discount.</summary>
    public decimal? MaxDiscountAmount { get; set; }
    public bool AppliesToNewPurchase { get; set; }
    public bool AppliesToRenewal { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    /// <summary>How many purchases may use it; null means no limit.</summary>
    public int? RedemptionLimit { get; set; }
    /// <summary>Set when the association stops it before EndsAt.</summary>
    public DateTimeOffset? EndedAt { get; set; }
    public Guid CreatedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>The promotion a business would get on a package now, with the money taken off the current price per purchase kind
/// (null when it does not apply to that kind).</summary>
public sealed record PackagePromotionOffer(Guid PromotionId, string Name, PromotionDiscountType DiscountType, decimal DiscountValue,
    decimal? MaxDiscountAmount, DateTimeOffset EndsAt, int? RemainingRedemptions, decimal? NewPurchaseDiscount, decimal? RenewalDiscount);
