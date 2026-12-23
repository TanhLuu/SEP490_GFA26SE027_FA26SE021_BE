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
    /// <summary>Who raised the request: Guid.Empty for one the platform raised by itself.</summary>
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
