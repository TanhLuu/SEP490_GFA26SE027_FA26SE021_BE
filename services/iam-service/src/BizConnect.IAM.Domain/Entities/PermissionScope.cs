using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

public sealed class PermissionScope
{
    public Guid PermissionId { get; set; }
    public ScopeType ScopeType { get; set; }
}
