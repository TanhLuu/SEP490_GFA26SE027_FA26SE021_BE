using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>
/// The legal dossier of an association reviewed by the platform. The association uploads the document types the Super Admin
/// shows to associations; a plan can be bought only after an INITIAL dossier is APPROVED. At most one open dossier per association.
/// </summary>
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
}
