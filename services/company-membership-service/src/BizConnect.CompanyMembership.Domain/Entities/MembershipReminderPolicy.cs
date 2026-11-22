namespace BizConnect.CompanyMembership.Domain.Entities;

/// <summary>An association's membership renewal reminder schedule set by its administrator: days before a membership
/// term ends (1–6 distinct values, 1–60 days; empty disables reminders). Absent means the default 7 and 1 days.
/// Association data (its own schema).</summary>
public sealed class MembershipReminderPolicy : IVersionedEntity
{
    public Guid TenantId { get; set; }
    public int[] DaysBefore { get; set; } = [];
    public Guid UpdatedByAccountId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
