using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

/// <summary>Values the owner asks the platform to change; null leaves a value as it is.</summary>
public class ChangeRequestInput
{
    [Required, StringLength(2000, MinimumLength = 10)] public string Reason { get; init; } = "";
    [StringLength(255)] public string? LegalName { get; init; }
    [StringLength(50)] public string? TaxId { get; init; }
    [StringLength(255)] public string? DisplayName { get; init; }
    [StringLength(320)] public string? Email { get; init; }
    [StringLength(50)] public string? Phone { get; init; }
    [StringLength(500)] public string? Address { get; init; }
    public DateOnly? FoundedDate { get; init; }
}
public sealed class ChangeRequestUpdateInput : ChangeRequestInput { [Required, Range(0, long.MaxValue)] public long? Version { get; init; } }

public sealed class ReverificationInput
{
    [Required, StringLength(2000, MinimumLength = 10)] public string Reason { get; init; } = "";
    [Required, MinLength(1), MaxLength(10)] public string[] DocumentTypes { get; init; } = [];
    [Range(1, 90)] public int DueDays { get; init; } = CompanyVerificationRules.DefaultDueDays;
    [Required] public VerificationSeverity? Severity { get; init; }
}
public sealed class VerificationMoreInfoInput : VersionCommand
{
    [Required, StringLength(2000, MinimumLength = 5)] public string Reason { get; init; } = "";
    /// <summary>Reverification only: replaces the requested document types and restarts the due date.</summary>
    [MaxLength(10)] public string[]? DocumentTypes { get; init; }
    [Range(1, 90)] public int? DueDays { get; init; }
}
public sealed class VerificationDecisionInput : VersionCommand
{
    [StringLength(2000)] public string? Reason { get; init; }
    /// <summary>Rejecting a reverification of an active company may also suspend it.</summary>
    public bool Suspend { get; init; }
}

/// <summary>The company's current verified values next to the proposal, so a reviewer sees old → new.</summary>
public sealed record VerifiedValues(string LegalName, string TaxId, string DisplayName, string? Email, string? Phone, string? Address,
    DateOnly? FoundedDate, CompanyStatus Status);
public sealed record VerificationDocumentView(Guid DocumentId, string DocumentType, string DocumentTypeName, string FileName,
    string ContentType, DateTimeOffset UploadedAt, bool Submitted);
public sealed record VerificationCaseView(CompanyVerificationCase Case, VerifiedValues Current, bool Overdue,
    IReadOnlyList<VerificationDocumentView> Documents, IReadOnlyList<CompanyVerificationHistory> History,
    IReadOnlyList<DocumentTypeRequirement> RequestedDocuments, IReadOnlyList<DocumentTypeRequirement> UploadableDocuments);
public sealed record VerificationCaseItem(Guid CaseId, Guid CompanyId, string CompanyDisplayName, string CompanyLegalName,
    VerificationCaseKind Kind, VerificationCaseStatus Status, VerificationSeverity? Severity, DateTimeOffset? DueAt, bool Overdue,
    DateTimeOffset? SubmittedAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<string> ProposedFields);
public sealed record VerificationCasePage(IReadOnlyList<VerificationCaseItem> Items, int Page, int PageSize, int Total);
public sealed record VerificationQueueCounts(int Submitted, int UnderReview, int AwaitingOwner, int Overdue);
public sealed record ProfileChangeView(Guid ChangeId, string Field, string? OldValue, string? NewValue, ProfileChangeSource Source, Guid? CaseId,
    DateTimeOffset ChangedAt);

public static class CompanyVerificationRules
{
    public const int DefaultDueDays = 14, MaximumDocuments = 20;
    public static readonly VerificationCaseStatus[] Open =
        [VerificationCaseStatus.AWAITING_OWNER, VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.UNDER_REVIEW];
    /// <summary>Cases the platform has to decide on (the owner has submitted them).</summary>
    public static readonly VerificationCaseStatus[] AwaitingReview = [VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.UNDER_REVIEW];
    public static bool IsOpen(VerificationCaseStatus status) => Open.Contains(status);
    /// <summary>Profile keys a change request proposes, so a queue shows what the company asks to change.</summary>
    public static string[] ProposedFields(CompanyVerificationCase item) => new (string Key, bool Set)[]
    {
        ("legalName", item.ProposedLegalName is not null), ("taxId", item.ProposedTaxId is not null),
        ("displayName", item.ProposedDisplayName is not null), ("email", item.ProposedEmail is not null),
        ("phone", item.ProposedPhone is not null), ("address", item.ProposedAddress is not null),
        ("foundedDate", item.ProposedFoundedDate is not null)
    }.Where(x => x.Set).Select(x => x.Key).ToArray();
    public static bool Overdue(CompanyVerificationCase item, DateTimeOffset now) =>
        item.Status == VerificationCaseStatus.AWAITING_OWNER && item.DueAt is { } due && due <= now;
    /// <summary>Legal identity values need a supporting document (business registration certificate).</summary>
    public static bool ChangesLegalIdentity(CompanyVerificationCase item) =>
        item.ProposedLegalName is not null || item.ProposedTaxId is not null || item.ProposedFoundedDate is not null;
    public static bool Transition(VerificationCaseStatus from, VerificationCaseStatus to) => (from, to) switch
    {
        (VerificationCaseStatus.AWAITING_OWNER, VerificationCaseStatus.SUBMITTED) => true,
        (VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.UNDER_REVIEW) => true,
        (VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW,
            VerificationCaseStatus.AWAITING_OWNER or VerificationCaseStatus.APPROVED or VerificationCaseStatus.REJECTED) => true,
        (VerificationCaseStatus.AWAITING_OWNER or VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW,
            VerificationCaseStatus.CANCELLED) => true,
        _ => false
    };
}
