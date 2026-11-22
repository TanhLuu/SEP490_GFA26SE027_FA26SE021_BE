using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetRolePermissions;

public sealed record GetRolePermissionsQuery(Guid RoleId) : IQuery<IReadOnlyList<PermissionView>>;
