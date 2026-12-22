using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

// Company is a global identity; Tenant relationships belong to Membership.
public sealed class Company : IVersionedEntity
{
    public Guid CompanyId { get; set; }
    public string TaxId { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public CompanyStatus Status { get; set; }
    public DateOnly? FoundedDate { get; set; }
    public string? Description { get; set; }
    public string? LogoObjectKey { get; set; }
    public bool PublicShowDescription { get; set; } = true;
    public bool PublicShowFoundedDate { get; set; } = true;
    public bool PublicShowEmail { get; set; }
    public bool PublicShowPhone { get; set; }
    public bool PublicShowAddress { get; set; }
    public bool PublicShowRepresentative { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    /// <summary>Set when the registration was cancelled before approval: the record is history and no longer holds its tax ID.</summary>
    public DateTimeOffset? RegistrationCancelledAt { get; set; }
    /// <summary>Whether this company holds its tax ID: from the moment its registration is submitted until that registration is
    /// cancelled. A draft holds nothing, so several drafts may carry one tax ID and the first to be submitted gets it.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool TaxIdReserved { get; set; } = true;
    /// <summary>Reason the platform gave for the current status (suspension or restoration), when and by whom.</summary>
    public string? StatusReason { get; set; }
    public DateTimeOffset? StatusChangedAt { get; set; }
    // Platform administrator identity stays out of owner-facing payloads.
    [System.Text.Json.Serialization.JsonIgnore] public Guid? StatusChangedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
