using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>
/// An association asks the platform to change its verified identity or contact values. The proposed values replace the
/// current ones only when a Super Admin approves. Status: AWAITING_TENANT (drafting or supplementing), SUBMITTED,
/// APPROVED, REJECTED or CANCELLED; at most one open request per association.
/// </summary>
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
    public string? ProposedTaxId { get; set; }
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
