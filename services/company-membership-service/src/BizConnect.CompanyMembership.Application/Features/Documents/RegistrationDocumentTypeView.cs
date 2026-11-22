using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Documents;

/// <summary>API shape of <see cref="RegistrationDocumentType"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record RegistrationDocumentTypeView(Guid DocumentTypeId, string Code, string Name, string? Description, ActiveStatus Status, bool IsRequired, bool ForBusiness, bool ForAssociation, bool RequiredForAssociation, long Version)
{
    public static RegistrationDocumentTypeView From(RegistrationDocumentType x) => new(x.DocumentTypeId, x.Code, x.Name, x.Description, x.Status, x.IsRequired, x.ForBusiness, x.ForAssociation, x.RequiredForAssociation, x.Version);
}
