using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

public sealed class RolePermission
{
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }
    public Guid? GrantedByAccountId { get; set; }
    public DateTimeOffset GrantedAt { get; set; }
}
