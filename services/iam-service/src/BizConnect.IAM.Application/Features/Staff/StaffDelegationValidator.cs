using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Staff;

/// <summary>Checks current Association Admin authority and every permission delegated to a new or pending Staff account.</summary>
public sealed class StaffDelegationValidator(IAuthorizationStore store, IScopedAuthorizationService authorization,
    ScopeRules rules, TimeProvider clock)
{
    public async Task<Role> ValidateAsync(Guid actor, Guid sessionId, Guid roleId, Scope target, CancellationToken ct,
        bool requirePermissions = false)
    {
        if (target.Type != ScopeType.TENANT || target.Id is null || target.Id == Guid.Empty)
            throw new IamException("INVALID_ASSIGNMENT_SCOPE");
        if (sessionId == Guid.Empty) throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
        await RequireAssociationAdminAsync(actor, target, ct);
        await RequireAsync(actor, sessionId, "iam.role_assignments.manage", target, ct);
        var role = await store.RoleAsync(roleId, ct) ?? throw new IamException("STAFF_ROLE_INVALID");
        if (role.RoleType != RoleType.CUSTOM || role.Status != RoleStatus.ACTIVE) throw new IamException("STAFF_ROLE_INVALID");
        if (!await rules.CompatibleAsync(role, target, ct)) throw new IamException("INVALID_ASSIGNMENT_SCOPE");
        var owner = ScopeRules.Owner(role);
        await RequireAsync(actor, sessionId, "iam.role_assignments.manage", owner, ct);
        var permissions = await store.RolePermissionsAsync(roleId, ct);
        if (requirePermissions && permissions.Count == 0)
            throw new IamException("STAFF_ROLE_EMPTY", ErrorKind.Conflict);
        foreach (var permission in permissions)
        {
            if (permission.Status != "ACTIVE" || !ScopeRules.CustomDelegable(permission) || !permission.AllowedScopes.Contains(owner.Type) || !permission.AllowedScopes.Contains(target.Type))
                throw new IamException("PERMISSION_NOT_ASSIGNABLE", ErrorKind.Forbidden);
            await RequireAsync(actor, sessionId, permission.Code, owner, ct);
            await RequireAsync(actor, sessionId, permission.Code, target, ct);
        }
        return role;
    }
    public Task RequireAssociationAdminAsync(Guid actor, Scope target, CancellationToken ct)
        => rules.RequireAssociationAdminAsync(store, actor, target, clock.GetUtcNow(), ct);
    private async Task RequireAsync(Guid actor, Guid session, string code, Scope scope, CancellationToken ct)
    {
        var decision = await authorization.AuthorizeAsync(actor, session, code, scope, ct);
        if (!decision.Allowed) throw new IamException(decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", ErrorKind.Forbidden);
    }
}
