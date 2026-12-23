using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListCompanyDocuments;
public sealed record ListCompanyDocumentsQuery(Guid CompanyId) : IRequest<CompanyDocumentsView>;

/// <summary>Every document type the platform shows to businesses, with what the company has sent for it. Read from the
/// stored dossiers; nothing here is a stored status.</summary>
/// <param name="BlockedReason">Why the owner cannot add optional documents on their own now; null when they can.</param>
/// <param name="OpenCaseId">The owner's own dossier still being prepared: more files go into it.</param>
public sealed record CompanyDocumentsView(string? BlockedReason, Guid? OpenCaseId, IReadOnlyList<CompanyDocumentItem> Documents);

/// <param name="ApprovedAt">When the current version was approved; it stays valid while a newer one is prepared or reviewed.</param>
/// <param name="ApprovedFiles">Files of the current version, from the latest approved dossier that holds the type.</param>
/// <param name="Progress">What the open dossier does with the type; null when it does not hold it.</param>
/// <param name="CanAdd">The owner can upload a file of this type on their own now.</param>
public sealed record CompanyDocumentItem(string Code, string Name, string? Description, bool Required, DateTimeOffset? ApprovedAt, IReadOnlyList<CompanyDocumentFile> ApprovedFiles, DocumentProgress? Progress, bool CanAdd);

/// <param name="RegistrationId">Set when the file came with the business registration, otherwise <paramref name="CaseId"/> is.</param>
public sealed record CompanyDocumentFile(Guid? RegistrationId, Guid? CaseId, Guid DocumentId, string FileName, string ContentType, DateTimeOffset UploadedAt);

public enum DocumentProgress
{
    /// <summary>The platform asks for it and no file has been added.</summary>
    REQUESTED,
    /// <summary>A file has been added; the dossier is not sent yet.</summary>
    DRAFT,
    /// <summary>The platform returned the dossier for more information.</summary>
    NEEDS_MORE,
    /// <summary>Sent, waiting for the platform's decision.</summary>
    IN_REVIEW
}
