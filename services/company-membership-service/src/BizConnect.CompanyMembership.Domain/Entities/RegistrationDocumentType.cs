using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Domain.Entities;
public sealed class RegistrationDocumentType : IVersionedEntity
{
    public Guid DocumentTypeId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public ActiveStatus Status { get; set; }
    /// <summary>Required in the business registration (only meaningful while the type is shown to businesses).</summary>
    public bool IsRequired { get; set; }
    /// <summary>Shown in the business registration and verification flows.</summary>
    public bool ForBusiness { get; set; } = true;
    /// <summary>Shown in the association legal dossier and change requests (read by Platform &amp; Tenant).</summary>
    public bool ForAssociation { get; set; }
    public bool RequiredForAssociation { get; set; }
    public long Version { get; set; }
}
