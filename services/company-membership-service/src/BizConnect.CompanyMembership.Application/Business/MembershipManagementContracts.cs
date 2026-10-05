using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipActionInput : VersionCommand
{
    [Required, StringLength(2000)] public string Reason { get; init; } = "";
}
public sealed class ChangeRequestInput : VersionCommand
{
    [Required] public MembershipChangeRequestType? RequestType { get; init; }
    public Guid? RequestedTierId { get; init; }
    [Required, StringLength(2000)] public string Reason { get; init; } = "";
}
public sealed class MembershipContactInput : VersionCommand
{
    public Guid? AccountId { get; init; }
    [Required, StringLength(150)] public string FullName { get; init; } = "";
    [StringLength(150)] public string? PositionTitle { get; init; }
    [EmailAddress, StringLength(320)] public string? Email { get; init; }
    [StringLength(30)] public string? Phone { get; init; }
    public bool IsPrimary { get; init; }
}
public sealed class MembershipTagInput
{
    public long? Version { get; init; }
    [Required, StringLength(100)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
}
public sealed class UnitTypeInput
{
    [Required, StringLength(80)] public string Code { get; init; } = "";
    [Required, StringLength(150)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
}
public sealed class OrganizationUnitInput
{
    public Guid UnitTypeId { get; init; }
    public Guid? ParentUnitId { get; init; }
    [Required, StringLength(200)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
}
public sealed class MemberOfferInput : VersionCommand
{
    [Required, StringLength(200)] public string Title { get; init; } = "";
    [Required, StringLength(16000)] public string Description { get; init; } = "";
    public DateTimeOffset? ValidFrom { get; init; }
    public DateTimeOffset? ValidTo { get; init; }
}
public sealed record MemberOfferView(MemberOffer Offer, bool EffectivelyVisible);
public static class MembershipManagementRules
{
    public static bool Transition(MembershipStatus from, MembershipStatus to) => from == MembershipStatus.ACTIVE &&
        to is MembershipStatus.SUSPENDED or MembershipStatus.EXPIRED or MembershipStatus.CANCELLED;
    public static bool Reactivate(MembershipStatus from) => from is MembershipStatus.SUSPENDED or MembershipStatus.EXPIRED;
    public static void Active(MembershipStatus status) => Rules.Require(status == MembershipStatus.ACTIVE, 409, "ACTIVE_MEMBERSHIP_REQUIRED");
    public static void Reason(string? reason) => Rules.Require(!string.IsNullOrWhiteSpace(reason) && reason.Length <= 2000, 400, "REASON_REQUIRED");
    public static void Period(DateTimeOffset? from, DateTimeOffset? to) => Rules.Require(
        (from is null || from.Value.Offset == TimeSpan.Zero) && (to is null || to.Value.Offset == TimeSpan.Zero) &&
        (to is null || from is null || to > from), 400, "INVALID_OFFER_PERIOD");
    public static bool Visible(MembershipStatus owner, MemberOffer offer, DateTimeOffset now) => owner == MembershipStatus.ACTIVE &&
        offer.Status == MemberOfferStatus.ACTIVE && (offer.ValidFrom is null || offer.ValidFrom <= now) && (offer.ValidTo is null || now < offer.ValidTo);
    public static void Hierarchy(Guid id, Guid? parent, IReadOnlyDictionary<Guid, Guid?> parents)
    {
        var seen = new HashSet<Guid> { id };
        while (parent is { } next)
        {
            Rules.Require(seen.Add(next), 409, "UNIT_HIERARCHY_CYCLE");
            Rules.Require(parents.ContainsKey(next), 404, "PARENT_UNIT_NOT_FOUND");
            parent = parents[next];
        }
    }
}
