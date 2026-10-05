using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Effective role grant at an external scope. External tenant/company/unit UUIDs have no cross-database foreign keys.</summary>
public sealed class AccountRoleAssignment
{
    public Guid AssignmentId { get; set; }
    public Guid AccountId { get; set; }
    public Guid RoleId { get; set; }
    public ScopeType TargetScopeType { get; set; }
    public Guid? TargetScopeId { get; set; }
    public RoleAssignmentStatus Status { get; set; }
    public RoleGrantSourceType GrantSourceType { get; set; }
    public Guid? GrantSourceId { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? RevokedByAccountId { get; set; }
    public string? RevokeReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public long Version { get; set; } = 0L;
}
