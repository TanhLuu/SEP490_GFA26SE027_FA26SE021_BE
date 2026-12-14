using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;

/// <summary>Replaces the permission set; each permission must be delegable by the caller and valid where the role is assigned.</summary>
public sealed class ReplaceRolePermissionsCommandHandler(IAuthorizationStore store, RoleActions roles, TimeProvider clock)
    : IRequestHandler<ReplaceRolePermissionsCommand, RoleView>
{
    public Task<RoleView> Handle(ReplaceRolePermissionsCommand command, CancellationToken ct) => store.TransactionAsync(async cancel =>
    {
        var (id, request) = (command.RoleId, command.Request);
        var role = await roles.RequireRoleAsync(id, "iam.role_permissions.manage", cancel);
        ScopeRules.Version(role.Version, request.Version);
        var codes = await roles.PermissionCodesAsync(request.PermissionCodes, role, cancel);
        await store.ReplacePermissionsAsync(role, codes, roles.Actor, clock.GetUtcNow(), cancel);
        roles.Event("RolePermissionsChanged", "Role", id, new { RoleId = id, ActorId = roles.Actor, role.OwnerScopeType, role.OwnerScopeId, PermissionCodes = codes });
        return ScopeRules.View(role) with { Version = role.Version + 1 };
    }, ct);
}
