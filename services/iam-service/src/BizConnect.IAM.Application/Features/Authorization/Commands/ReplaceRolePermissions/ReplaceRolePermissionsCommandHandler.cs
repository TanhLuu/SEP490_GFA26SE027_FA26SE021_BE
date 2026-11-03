using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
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
        if (request.PermissionCodes is null || request.PermissionCodes.Count > 100 || request.PermissionCodes.Any(string.IsNullOrWhiteSpace)) throw new IamException("INVALID_PERMISSIONS");
        var codes = request.PermissionCodes.Select(x => x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (codes.Length != request.PermissionCodes.Count) throw new IamException("DUPLICATE_PERMISSION_CODE");
        var permissions = (await store.PermissionsAsync(cancel)).Where(p => codes.Contains(p.Code)).ToArray();
        if (permissions.Length != codes.Length) throw new IamException("INVALID_PERMISSIONS");
        await roles.ValidateDelegationAsync(permissions, ScopeRules.Owner(role), cancel);
        foreach (var target in await store.AssignedScopesAsync(id, cancel))
            if (permissions.Any(p => !p.AllowedScopes.Contains(target))) throw new IamException("PERMISSION_SCOPE_MISMATCH");
        await store.ReplacePermissionsAsync(role, codes, roles.Actor, clock.GetUtcNow(), cancel);
        roles.Event("RolePermissionsChanged", "Role", id, new { RoleId = id, ActorId = roles.Actor, role.OwnerScopeType, role.OwnerScopeId, PermissionCodes = codes });
        return ScopeRules.View(role) with { Version = role.Version + 1 };
    }, ct);
}
