using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>
/// An association asks the platform to change its verified identity or contact values. The proposed values replace the
/// current ones only when a Super Admin approves. Status: AWAITING_TENANT (drafting or supplementing), SUBMITTED,
/// APPROVED, REJECTED or CANCELLED; at most one open request per association.
/// </summary>
public sealed class TenantChangeRequest
{
    public Guid RequestId { get; set; }
    public Guid TenantId { get; set; }
    public TenantChangeRequestStatus Status { get; set; }
    public string Reason { get; set; } = "";
    public string? ProposedLegalName { get; set; }
    public string? ProposedDisplayName { get; set; }
    public string? ProposedShortName { get; set; }
    public string? ProposedContactEmail { get; set; }
    public string? ProposedContactPhone { get; set; }
    public string? ProposedAddressText { get; set; }
    public Guid RequestedByAccountId { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    // Platform administrator identity stays out of association-facing payloads.
    [System.Text.Json.Serialization.JsonIgnore] public Guid? DecidedByAccountId { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    /// <summary>The platform's latest message: what to supplement or why the request was rejected.</summary>
    public string? DecisionReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}

/// <summary>Evidence attached to a change request (stored in the database, like support attachments).</summary>
public sealed class TenantChangeAttachment
{
    public Guid AttachmentId { get; set; }
    public Guid RequestId { get; set; }
    public Guid UploadedByAccountId { get; set; }
    /// <summary>The association document type (Super Admin catalog) this file proves; null on attachments made before types existed.</summary>
    public string? DocumentTypeCode { get; set; }
    public string? DocumentTypeName { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string ChecksumSha256 { get; set; } = "";
    public int Size { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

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
