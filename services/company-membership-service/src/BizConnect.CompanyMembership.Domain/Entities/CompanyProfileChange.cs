using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

/// <summary>Append-only record of one changed profile value (the database refuses UPDATE, DELETE and TRUNCATE).
/// Values are encrypted because some of them are personal data.</summary>
public sealed class CompanyProfileChange
{
    public Guid ChangeId { get; set; }
    public Guid CompanyId { get; set; }
    public string Field { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    /// <summary>OWNER_EDIT (a freely editable value) or CASE_APPROVED (a value the platform approved).</summary>
    public ProfileChangeSource Source { get; set; }
    public Guid? CaseId { get; set; }
    public Guid ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}
