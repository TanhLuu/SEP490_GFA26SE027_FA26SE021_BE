using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

public sealed class Permission
{
    public Guid PermissionId { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string ServiceName { get; set; }
    public bool IsCustomAssignable { get; set; } = true;
    public PermissionStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
