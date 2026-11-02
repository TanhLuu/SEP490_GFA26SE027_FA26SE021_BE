using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>
/// The legal dossier of an association reviewed by the platform. The association uploads the document types the Super Admin
/// shows to associations; a plan can be bought only after an INITIAL dossier is APPROVED. At most one open dossier per association.
/// </summary>
public sealed class AssociationVerification
{
    public Guid VerificationId { get; set; }
    public Guid TenantId { get; set; }
    public AssociationVerificationKind Kind { get; set; }
    public AssociationVerificationStatus Status { get; set; }
    /// <summary>Document type codes the platform asked for (reverification only).</summary>
    public string[] RequestedDocumentTypes { get; set; } = [];
    /// <summary>The platform's reason for a reverification.</summary>
    public string? Reason { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public AssociationVerificationSeverity? Severity { get; set; }
    /// <summary>This dossier owns the current suspension. A manual platform decision releases that ownership.</summary>
    public bool SuspendedByCase { get; set; }
    /// <summary>The platform's latest message: what to supplement, or why the dossier was rejected.</summary>
    public string? DecisionReason { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    // Platform administrator identity stays out of association-facing payloads.
    [System.Text.Json.Serialization.JsonIgnore] public Guid? DecidedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }

    public bool IsOpen => Status is AssociationVerificationStatus.DRAFT or AssociationVerificationStatus.SUBMITTED
        or AssociationVerificationStatus.NEED_MORE_INFO;

    /// <summary>The association may add or remove files (it has the dossier in hand).</summary>
    public bool IsEditable => Status is AssociationVerificationStatus.DRAFT or AssociationVerificationStatus.NEED_MORE_INFO;

    public bool IsOverdue(DateTimeOffset now) => IsEditable && DueAt is { } due && due <= now;

    public bool RestoreOwnedSuspension(Tenant tenant, Guid actor, string reason, DateTimeOffset now)
    {
        if (!SuspendedByCase || tenant.TenantId != TenantId || tenant.Status != TenantStatus.SUSPENDED) return false;
        tenant.Restore(actor, reason, now);
        SuspendedByCase = false;
        return true;
    }
}

/// <summary>One uploaded file. Type code, name and requirement are copied when uploaded, so later catalog edits keep the history.</summary>
public sealed class AssociationVerificationDocument
{
    public Guid DocumentId { get; set; }
    public Guid VerificationId { get; set; }
    public string DocumentTypeCode { get; set; } = "";
    public string DocumentTypeName { get; set; } = "";
    public bool Required { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string ChecksumSha256 { get; set; } = "";
    public int Size { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public Guid UploadedByAccountId { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
}

/// <summary>Append-only status changes of a dossier.</summary>
public sealed class AssociationVerificationHistory
{
    public Guid HistoryId { get; set; }
    public Guid VerificationId { get; set; }
    public AssociationVerificationStatus? FromStatus { get; set; }
    public AssociationVerificationStatus ToStatus { get; set; }
    public string? Reason { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public Guid? ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}
