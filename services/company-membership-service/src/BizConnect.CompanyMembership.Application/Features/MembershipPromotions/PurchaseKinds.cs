using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
public static class PurchaseKinds
{
    /// <summary>Renewal: buying the same package again after at least one paid term; anything else (first package or a

    /// switch to another package) is a new purchase.</summary>
    public static PackagePurchaseKind Of(Membership member, Guid packageId) => member.EndsAt is not null && member.PackageId == packageId ? PackagePurchaseKind.RENEWAL : PackagePurchaseKind.NEW_PURCHASE;
}
