using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

/// <summary>A document type the Super Admin shows to associations (owned by the Company &amp; Membership catalog).</summary>
public sealed record AssociationDocumentType(string Code, string Name, string? Description, bool Required);

/// <summary>Reads the shared document catalog with the caller's own sign-in; fails closed when it cannot be read.</summary>
public interface IAssociationDocumentCatalog
{
    Task<IReadOnlyList<AssociationDocumentType>> ListAsync(CancellationToken ct);
}

public sealed record AssociationVerificationDocumentView(Guid DocumentId, Guid VerificationId, string DocumentTypeCode,
    string DocumentTypeName, bool Required, string FileName, string ContentType, int Size, DateTimeOffset UploadedAt, bool Submitted);

public sealed record AssociationVerificationHistoryView(AssociationVerificationStatus? FromStatus, AssociationVerificationStatus ToStatus,
    string? Reason, DateTimeOffset ChangedAt);

/// <summary>A type on the checklist of the open dossier: whether it is required and whether a file has been added for it.</summary>
public sealed record AssociationDocumentChecklistItem(string Code, string Name, string? Description, bool Required, bool Uploaded);

public sealed record AssociationVerificationView(AssociationVerification Verification,
    IReadOnlyList<AssociationVerificationDocumentView> Documents, IReadOnlyList<AssociationVerificationHistoryView> History, bool Overdue);

/// <summary>One file the association has sent: from a legal dossier or attached to a change request of its profile.</summary>
public sealed record AssociationSubmittedDocumentView(string Source, Guid SourceId, string SourceStatus, Guid FileId,
    string? DocumentTypeCode, string? DocumentTypeName, string FileName, string ContentType, int Size, DateTimeOffset UploadedAt);

/// <summary>Everything an association (or the Super Admin) sees about its legal standing.</summary>
public sealed record AssociationLegalView(Guid TenantId, string TenantName, string TenantStatus, DateTimeOffset? VerifiedAt,
    bool CanPurchase, AssociationVerificationView? Current, IReadOnlyList<AssociationDocumentChecklistItem> Checklist,
    IReadOnlyList<AssociationVerificationView> Previous, IReadOnlyList<AssociationSubmittedDocumentView> SubmittedDocuments);

public sealed record AssociationVerificationQueueItem(Guid VerificationId, Guid TenantId, string TenantName, string TenantStatus,
    AssociationVerificationKind Kind, AssociationVerificationStatus Status, DateTimeOffset? SubmittedAt, DateTimeOffset? DueAt,
    bool Overdue, int DocumentCount, DateTimeOffset UpdatedAt);

public sealed record AssociationLegalBadge(Guid TenantId, bool Verified, DateTimeOffset? VerifiedAt, bool ReverificationOverdue);

public sealed record AssociationVerificationFile(string FileName, string ContentType, byte[] Content);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationVerificationVersion
{
    [Range(1, long.MaxValue)] public long Version { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationVerificationDecision
{
    [Range(1, long.MaxValue)] public long Version { get; init; }
    [StringLength(1000)] public string? Reason { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationReverificationRequest
{
    [Required, MinLength(1), MaxLength(10)] public string[] DocumentTypes { get; init; } = [];
    [Required, StringLength(1000, MinimumLength = 5)] public string Reason { get; init; } = "";
    [Range(1, 90)] public int DueDays { get; init; } = 14;
    public AssociationVerificationSeverity Severity { get; init; } = AssociationVerificationSeverity.NOTICE;
}
