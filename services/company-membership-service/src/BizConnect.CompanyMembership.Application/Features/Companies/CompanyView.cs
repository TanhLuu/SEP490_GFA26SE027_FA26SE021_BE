using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Companies;

/// <summary>API shape of <see cref="Company"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record CompanyView(Guid CompanyId, string TaxId, string LegalName, string DisplayName, string? Email, string? Phone, string? Address, CompanyStatus Status, DateOnly? FoundedDate, string? Description, string? LogoObjectKey, bool PublicShowDescription, bool PublicShowFoundedDate, bool PublicShowEmail, bool PublicShowPhone, bool PublicShowAddress, bool PublicShowRepresentative, DateTimeOffset? VerifiedAt, string? StatusReason, DateTimeOffset? StatusChangedAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version)
{
    public static CompanyView From(Company x) => new(x.CompanyId, x.TaxId, x.LegalName, x.DisplayName, x.Email, x.Phone, x.Address, x.Status, x.FoundedDate, x.Description, x.LogoObjectKey, x.PublicShowDescription, x.PublicShowFoundedDate, x.PublicShowEmail, x.PublicShowPhone, x.PublicShowAddress, x.PublicShowRepresentative, x.VerifiedAt, x.StatusReason, x.StatusChangedAt, x.CreatedAt, x.UpdatedAt, x.Version);
}
