using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipPackageSubscription
{
    public Guid SubscriptionId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid PackageVersionId { get; set; }
    public Guid ClientRequestId { get; set; }
    public Guid? BillingInvoiceId { get; set; }
    public PackageSubscriptionStatus Status { get; set; } = PackageSubscriptionStatus.PENDING;
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public MembershipPackageOperation Operation { get; set; } = MembershipPackageOperation.PURCHASE;
    /// <summary>Effective end on plan change or departure; the original paid dates and invoice remain unchanged.</summary>
    public DateTimeOffset? ReplacedAt { get; set; }
    /// <summary>NEW_PURCHASE or RENEWAL; null on purchases made before promotions existed.</summary>
    public PackagePurchaseKind? PurchaseKind { get; set; }
    /// <summary>Promotion applied at purchase, its name and the money taken off the version price (0 when none).</summary>
    public Guid? PromotionId { get; set; }
    public string? PromotionName { get; set; }
    public decimal DiscountAmount { get; set; }
}

public enum MembershipPackageOperation { PURCHASE, RENEW, CHANGE_PLAN }
