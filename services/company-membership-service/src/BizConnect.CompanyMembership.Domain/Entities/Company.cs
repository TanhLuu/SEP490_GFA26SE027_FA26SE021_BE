using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

// Company is a global identity; Tenant relationships belong to Membership.
public sealed class Company : IVersionedEntity
{
    public Guid CompanyId { get; set; }
    public string TaxId { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public CompanyStatus Status { get; set; }
    public DateOnly? FoundedDate { get; set; }
    public string? WebsiteUrl { get; set; }
    public string? Description { get; set; }
    public string? LogoObjectKey { get; set; }
    public string? CompanySize { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
