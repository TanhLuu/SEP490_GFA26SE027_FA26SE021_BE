using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipHistory
{
    public Guid HistoryId { get; set; }
    public Guid MembershipId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public MembershipStatus? FromStatus { get; set; }
    public MembershipStatus? ToStatus { get; set; }
    public Guid? FromPackageId { get; set; }
    public Guid? ToPackageId { get; set; }
    public string? Reason { get; set; }
    public Guid? ChangedByAccountId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
