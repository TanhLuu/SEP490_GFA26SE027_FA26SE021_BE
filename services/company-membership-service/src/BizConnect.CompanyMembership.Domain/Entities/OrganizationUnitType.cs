using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

// Associations choose their own unit types; no fixed Chapter taxonomy.
public sealed class OrganizationUnitType
{
    public Guid UnitTypeId { get; set; }
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ActiveStatus Status { get; set; }
}
