using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

// Tenant management labels are independent of Company industries and Organization Units.
public sealed class MembershipTag : IVersionedEntity
{
    public Guid MembershipTagId { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ActiveStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
