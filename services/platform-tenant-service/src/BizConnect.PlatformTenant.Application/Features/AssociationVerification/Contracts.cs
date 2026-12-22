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

/// <param name="RemovedAt">A reviewed file the association later removed: kept as evidence, no longer in the current dossier.</param>
public sealed record AssociationVerificationDocumentView(Guid DocumentId, Guid VerificationId, string DocumentTypeCode, string DocumentTypeName, bool Required, string FileName, string ContentType, int Size, DateTimeOffset UploadedAt, bool Submitted, DateTimeOffset? RemovedAt = null);
public sealed record AssociationVerificationHistoryView(AssociationVerificationStatus? FromStatus, AssociationVerificationStatus ToStatus, string? Reason, DateTimeOffset ChangedAt);
/// <summary>A type on the checklist of the open dossier: whether it is required and whether a file has been added for it.</summary>
public sealed record AssociationDocumentChecklistItem(string Code, string Name, string? Description, bool Required, bool Uploaded);
public sealed record AssociationVerificationView(LegalVerificationCase Verification, IReadOnlyList<AssociationVerificationDocumentView> Documents, IReadOnlyList<AssociationVerificationHistoryView> History, bool Overdue);
/// <summary>One file the association has sent: from a legal dossier or attached to a change request of its profile.</summary>
/// <param name="RemovedAt">The association removed this reviewed file from its current dossier or request; it stays as history.</param>
public sealed record AssociationSubmittedDocumentView(string Source, Guid SourceId, string SourceStatus, Guid FileId, string? DocumentTypeCode, string? DocumentTypeName, string FileName, string ContentType, int Size, DateTimeOffset UploadedAt, DateTimeOffset? RemovedAt = null);
/// <summary>Everything an association (or the Super Admin) sees about its legal standing.</summary>
public sealed record AssociationLegalView(Guid TenantId, string TenantName, string TenantStatus, DateTimeOffset? VerifiedAt, bool CanPurchase, AssociationVerificationView? Current, IReadOnlyList<AssociationDocumentChecklistItem> Checklist, IReadOnlyList<AssociationVerificationView> Previous, IReadOnlyList<AssociationSubmittedDocumentView> SubmittedDocuments, string? TaxId = null);
public sealed record AssociationVerificationQueueItem(Guid VerificationId, Guid TenantId, string TenantName, string TenantStatus, AssociationVerificationKind Kind, AssociationVerificationStatus Status, DateTimeOffset? SubmittedAt, DateTimeOffset? DueAt, bool Overdue, int DocumentCount, DateTimeOffset UpdatedAt, AssociationVerificationSeverity? Severity = null, DateTimeOffset? DecidedAt = null);
public sealed record AssociationLegalBadge(Guid TenantId, bool Verified, DateTimeOffset? VerifiedAt, bool ReverificationOverdue);
public sealed record AssociationVerificationFile(string FileName, string ContentType, byte[] Content);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationVerificationVersion
{
    [Range(1, long.MaxValue)]
    public long Version { get; init; }
}

/// <summary>Sends the dossier for review. With the first dossier the association declares its own tax ID; an
/// omitted value keeps the one already declared. Later changes go through a profile change request.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationLegalSubmission
{
    [Range(1, long.MaxValue)]
    public long Version { get; init; }

    [StringLength(20)]
    public string? TaxId { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationVerificationDecision
{
    [Range(1, long.MaxValue)]
    public long Version { get; init; }

    [StringLength(1000)]
    public string? Reason { get; init; }
}

/// <summary>The deadline is always 14 days, and the documents decide whether missing it suspends the association: all
/// required or all optional, never both.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssociationReverificationRequest
{
    [Required, MinLength(1), MaxLength(10)]
    public string[] DocumentTypes { get; init; } = [];

    [Required, StringLength(1000, MinimumLength = 5)]
    public string Reason { get; init; } = "";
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
    Task<(AssociationVerificationQueueRow[] Items, int Total)> QueueAsync(AssociationVerificationStatus[]? statuses, DateTimeOffset? dueBy, int page, int pageSize, CancellationToken ct, DateTimeOffset? submittedBefore = null);
    Task<DateTimeOffset?> VerifiedAtAsync(Guid tenantId, CancellationToken ct);
    Task<bool> ApprovedAsync(Guid tenantId, CancellationToken ct);
    /// <summary>Every approved dossier, however many came after it (<see cref="CasesAsync"/> returns only recent ones).</summary>
    Task<Guid[]> ApprovedIdsAsync(Guid tenantId, CancellationToken ct);
    /// <summary>Whether an association other than <paramref name="exceptTenantId"/> holds this (normalized) tax ID.</summary>
    Task<bool> TaxIdTakenAsync(string taxId, Guid exceptTenantId, CancellationToken ct);
}

public interface IAssociationVerificationFiles
{
    /// <summary>Files added since the last submission, optionally of one document type.</summary>
    /// <summary>Files currently in the dossier (removed ones excluded), optionally of one type.</summary>
    Task<int> CountCurrentAsync(Guid verificationId, CancellationToken ct, string? documentType = null);
    Task<AssociationVerificationDocument?> FindAsync(Guid documentId, Guid? verificationId, Guid? tenantId, bool tracking, CancellationToken ct);
    /// <param name="includeRemoved">Also reviewed files the association removed (history views only).</param>
    Task<AssociationVerificationDocument[]> DocumentsAsync(Guid[] cases, CancellationToken ct, bool includeRemoved = false);
    Task<AssociationVerificationHistory[]> HistoryAsync(Guid[] cases, CancellationToken ct);
    /// <summary>Attachments of change requests that were sent for review (files added since the last submission excluded).</summary>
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
    /// <summary>Writes pending changes inside the current lock without committing (one open dossier per association).</summary>
    Task FlushAsync(CancellationToken ct);
}
