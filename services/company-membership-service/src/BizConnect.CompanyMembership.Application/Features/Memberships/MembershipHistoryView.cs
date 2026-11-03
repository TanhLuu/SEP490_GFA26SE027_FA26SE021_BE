using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;

/// <summary>API shape of <see cref="MembershipHistory"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record MembershipHistoryView(Guid HistoryId, Guid MembershipId, string EventType, MembershipStatus? FromStatus, MembershipStatus? ToStatus, Guid? ToPackageId, string? Reason, Guid? ChangedByAccountId, DateTimeOffset OccurredAt)
{
    public static MembershipHistoryView From(MembershipHistory x) => new(x.HistoryId, x.MembershipId, x.EventType, x.FromStatus, x.ToStatus, x.ToPackageId, x.Reason, x.ChangedByAccountId, x.OccurredAt);
}
