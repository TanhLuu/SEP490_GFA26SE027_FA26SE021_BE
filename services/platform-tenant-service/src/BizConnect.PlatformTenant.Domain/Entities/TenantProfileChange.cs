using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>Append-only record of one changed association value (the database refuses UPDATE, DELETE and TRUNCATE).</summary>
/// <summary>Append-only record of one changed association value (the database refuses UPDATE, DELETE and TRUNCATE).</summary>
public sealed class TenantProfileChange
{
    public Guid ChangeId { get; set; }
    public Guid TenantId { get; set; }
    public string Field { get; set; } = "";
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    /// <summary>TENANT_EDIT (a freely editable value) or REQUEST_APPROVED (a value the platform approved).</summary>
    public TenantProfileChangeSource Source { get; set; }
    public Guid? RequestId { get; set; }
    public Guid ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}
