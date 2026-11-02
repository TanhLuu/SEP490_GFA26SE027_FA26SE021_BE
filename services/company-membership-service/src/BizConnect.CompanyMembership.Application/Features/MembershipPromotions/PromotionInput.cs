using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
public sealed class PromotionInput
{
    public Guid PackageId { get; init; }

    [Required, StringLength(150)]
    public string Name { get; init; } = "";

    [Required]
    public PromotionDiscountType? DiscountType { get; init; }
    public decimal DiscountValue { get; init; }
    public decimal? MaxDiscountAmount { get; init; }
    public bool AppliesToNewPurchase { get; init; }
    public bool AppliesToRenewal { get; init; }
    /// <summary>Null starts it now.</summary>
    public DateTimeOffset? StartsAt { get; init; }
    public DateTimeOffset EndsAt { get; init; }
    public int? RedemptionLimit { get; init; }
}
