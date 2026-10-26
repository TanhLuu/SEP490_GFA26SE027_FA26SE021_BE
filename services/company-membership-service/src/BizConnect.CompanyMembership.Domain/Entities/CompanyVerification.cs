using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

/// <summary>
/// A platform review of a verified company. CHANGE_REQUEST carries the values the owner proposes; they replace the
/// company's values only when the platform approves. REVERIFICATION asks the owner for documents again.
/// </summary>
public sealed class CompanyVerificationCase : IVersionedEntity
{
    public Guid CaseId { get; set; }
    public Guid CompanyId { get; set; }
    public VerificationCaseKind Kind { get; set; }
    public VerificationCaseStatus Status { get; set; }
    public VerificationSeverity? Severity { get; set; }
    /// <summary>The owner's reason for a change request; the platform's reason for a reverification.</summary>
    public string Reason { get; set; } = string.Empty;
    /// <summary>Document type codes the platform asked for (reverification).</summary>
    public string[] RequestedDocumentTypes { get; set; } = [];
    public DateTimeOffset? DueAt { get; set; }
    public string? ProposedLegalName { get; set; }
    public string? ProposedTaxId { get; set; }
    public string? ProposedDisplayName { get; set; }
    public string? ProposedEmail { get; set; }
    public string? ProposedPhone { get; set; }
    public string? ProposedAddress { get; set; }
    public DateOnly? ProposedFoundedDate { get; set; }
    /// <summary>The company was suspended because of this case, so approving or withdrawing it restores the company.</summary>
    public bool SuspendedByCase { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public Guid OpenedByAccountId { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    // Platform administrator identity stays out of owner-facing payloads.
    [System.Text.Json.Serialization.JsonIgnore] public Guid? DecidedByAccountId { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    /// <summary>The platform's latest message to the owner: what to supplement, or why the case was rejected.</summary>
    public string? DecisionReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}

public sealed class CompanyVerificationDocument
{
    public Guid DocumentId { get; set; }
    public Guid CaseId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public string ChecksumSha256 { get; set; } = string.Empty;
    public DateTimeOffset UploadedAt { get; set; }
}

public sealed class CompanyVerificationHistory
{
    public Guid HistoryId { get; set; }
    public Guid CaseId { get; set; }
    public VerificationCaseStatus? FromStatus { get; set; }
    public VerificationCaseStatus ToStatus { get; set; }
    public string? Reason { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public Guid? ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}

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
    public string Source { get; set; } = string.Empty;
    public Guid? CaseId { get; set; }
    public Guid ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}
