using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Permission definition owned by PLATFORM, TENANT or COMPANY. Ownership is distinct from an assignment's target scope.</summary>
public sealed class Role
{
    public Guid RoleId { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public RoleType RoleType { get; set; }
    public OwnerScopeType OwnerScopeType { get; set; }
    public Guid? OwnerScopeId { get; set; }
    public RoleStatus Status { get; set; }
    public Guid? CreatedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; } = 0L;
}
