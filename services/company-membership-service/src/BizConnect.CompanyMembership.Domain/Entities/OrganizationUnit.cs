using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class OrganizationUnit
{
    public Guid OrganizationUnitId { get; set; }
    public Guid TenantId { get; set; }
    public Guid UnitTypeId { get; set; }
    public Guid? ParentUnitId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public OrganizationUnitStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
