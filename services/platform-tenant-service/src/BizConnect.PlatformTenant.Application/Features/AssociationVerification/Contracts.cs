using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification;
/// <summary>A document type the Super Admin shows to associations (owned by the Company &amp; Membership catalog).</summary>
public sealed record AssociationDocumentType(string Code, string Name, string? Description, bool Required);
/// <summary>Reads the shared document catalog with the caller's own sign-in; fails closed when it cannot be read.</summary>
public interface IAssociationDocumentCatalog
{
    Task<IReadOnlyList<AssociationDocumentType>> ListAsync(CancellationToken ct);
}
/// <summary>The same catalog for the platform's own background checks, read with Platform's machine credential.</summary>
public interface IAssociationDocumentRequirements
{
    Task<IReadOnlyList<AssociationDocumentType>> ListAsync(Guid tenantId, CancellationToken ct);
}
/// <summary>Associations the required-document check looks at: active ones, and suspended ones whose request may close.</summary>
public interface IAssociationEnforcementTargets
{
    Task<Guid[]> EnforceableTenantIdsAsync(CancellationToken ct);
}

public sealed record AssociationVerificationDocumentView(Guid DocumentId, Guid VerificationId, string DocumentTypeCode, string DocumentTypeName, bool Required, string FileName, string ContentType, int Size, DateTimeOffset UploadedAt, bool Submitted);
public sealed record AssociationVerificationHistoryView(AssociationVerificationStatus? FromStatus, AssociationVerificationStatus ToStatus, string? Reason, DateTimeOffset ChangedAt);
/// <summary>A type on the checklist of the open dossier: whether it is required and whether a file has been added for it.</summary>
public sealed record AssociationDocumentChecklistItem(string Code, string Name, string? Description, bool Required, bool Uploaded);
public sealed record AssociationVerificationView(LegalVerificationCase Verification, IReadOnlyList<AssociationVerificationDocumentView> Documents, IReadOnlyList<AssociationVerificationHistoryView> History, bool Overdue);
/// <summary>One file the association has sent: from a legal dossier or attached to a change request of its profile.</summary>
public sealed record AssociationSubmittedDocumentView(string Source, Guid SourceId, string SourceStatus, Guid FileId, string? DocumentTypeCode, string? DocumentTypeName, string FileName, string ContentType, int Size, DateTimeOffset UploadedAt);
/// <summary>Everything an association (or the Super Admin) sees about its legal standing.</summary>
public sealed record AssociationLegalView(Guid TenantId, string TenantName, string TenantStatus, DateTimeOffset? VerifiedAt, bool CanPurchase, AssociationVerificationView? Current, IReadOnlyList<AssociationDocumentChecklistItem> Checklist, IReadOnlyList<AssociationVerificationView> Previous, IReadOnlyList<AssociationSubmittedDocumentView> SubmittedDocuments);
public sealed record AssociationVerificationQueueItem(Guid VerificationId, Guid TenantId, string TenantName, string TenantStatus, AssociationVerificationKind Kind, AssociationVerificationStatus Status, DateTimeOffset? SubmittedAt, DateTimeOffset? DueAt, bool Overdue, int DocumentCount, DateTimeOffset UpdatedAt);
public sealed record AssociationLegalBadge(Guid TenantId, bool Verified, DateTimeOffset? VerifiedAt, bool ReverificationOverdue);
public sealed record AssociationVerificationFile(string FileName, string ContentType, byte[] Content);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationVerificationVersion
{
    [Range(1, long.MaxValue)]
    public long Version { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationVerificationDecision
{
    [Range(1, long.MaxValue)]
    public long Version { get; init; }

    [StringLength(1000)]
    public string? Reason { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationReverificationRequest
{
    [Required, MinLength(1), MaxLength(10)]
    public string[] DocumentTypes { get; init; } = [];

    [Required, StringLength(1000, MinimumLength = 5)]
    public string Reason { get; init; } = "";

    [Range(1, 90)]
    public int DueDays { get; init; } = 14;
    public AssociationVerificationSeverity Severity { get; init; } = AssociationVerificationSeverity.NOTICE;
}

// Primitive persistence ports. Authorization, legal transitions, notices and file policy belong to handlers.
public sealed record AssociationVerificationQueueRow(LegalVerificationCase Verification, string TenantName, TenantStatus TenantStatus, int DocumentCount);
public sealed record AssociationChangeFile(TenantChangeAttachment Attachment, string Status);
public interface IAssociationVerificationReader
{
    Task<AssociationRegistration?> RegistrationAsync(Guid id, CancellationToken ct);
    Task<Tenant?> TenantAsync(Guid tenantId, CancellationToken ct);
    Task<LegalVerificationCase?> CaseAsync(Guid id, bool tracking, CancellationToken ct);
    Task<LegalVerificationCase?> OpenAsync(Guid tenantId, bool tracking, CancellationToken ct);
    Task<LegalVerificationCase[]> CasesAsync(Guid tenantId, CancellationToken ct);
    Task<AssociationVerificationQueueRow[]> QueueAsync(AssociationVerificationStatus[] statuses, CancellationToken ct);
    Task<DateTimeOffset?> VerifiedAtAsync(Guid tenantId, CancellationToken ct);
    Task<bool> ApprovedAsync(Guid tenantId, CancellationToken ct);
}

public interface IAssociationVerificationFiles
{
    Task<int> CountAsync(Guid verificationId, CancellationToken ct);
    Task<AssociationVerificationDocument?> FindAsync(Guid documentId, Guid? verificationId, Guid? tenantId, bool tracking, CancellationToken ct);
    Task<AssociationVerificationDocument[]> DocumentsAsync(Guid[] cases, CancellationToken ct);
    Task<AssociationVerificationHistory[]> HistoryAsync(Guid[] cases, CancellationToken ct);
    Task<AssociationChangeFile[]> SubmittedChangesAsync(Guid tenantId, CancellationToken ct);
}

public interface IAssociationVerificationWriter
{
    Task InLockAsync(Guid tenantId, Func<Tenant?, Task> work, CancellationToken ct);
    void AddCase(LegalVerificationCase verification);
    void AddDocument(AssociationVerificationDocument document);
    void RemoveDocument(AssociationVerificationDocument document);
    void AddHistory(AssociationVerificationHistory history);
    void AddOutbox(OutboxMessage message);
}
