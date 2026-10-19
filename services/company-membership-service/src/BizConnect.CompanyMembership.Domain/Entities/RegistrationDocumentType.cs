using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Domain.Entities;
public sealed class RegistrationDocumentType : IVersionedEntity
{
    public Guid DocumentTypeId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public ActiveStatus Status { get; set; }
    public bool IsRequired { get; set; }
    public bool IsSystemRequired { get; set; }
    public long Version { get; set; }
}
