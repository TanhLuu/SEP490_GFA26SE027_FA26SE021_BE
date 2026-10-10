using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Invitations;

/// <summary>Rechecks current delegable permissions so an invitation cannot preserve authority the inviter has since lost.</summary>
public sealed class InvitationDelegationValidator(IAuthorizationStore store, IScopedAuthorizationService authorization,
    IAccountLifecycleStore accounts, ScopeRules rules, TimeProvider clock)
{
    public async Task<Role> ValidateAsync(Guid actor, Guid? sessionId, Guid roleId, Scope target, CancellationToken ct)
    {
        InvitationRules.Target(target.Type, target.Id ?? Guid.Empty);
        await RequireAssociationAdminAsync(actor, target, ct);
        await RequireAsync(actor, sessionId, "iam.access_invitations.manage", target, ct);
        await RequireAsync(actor, sessionId, "iam.role_assignments.manage", target, ct);
        var role = await store.RoleAsync(roleId, ct) ?? throw new IamException("INVITATION_ROLE_INVALID");
        if (role.RoleType != RoleType.CUSTOM || role.Status != RoleStatus.ACTIVE) throw new IamException("INVITATION_ROLE_INVALID");
        if (!await rules.CompatibleAsync(role, target, ct)) throw new IamException("INVALID_ASSIGNMENT_SCOPE");
        var owner = ScopeRules.Owner(role);
        await RequireAsync(actor, sessionId, "iam.role_assignments.manage", owner, ct);
        foreach (var permission in await store.RolePermissionsAsync(roleId, ct))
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
    private async Task RequireAsync(Guid actor, Guid? session, string code, Scope scope, CancellationToken ct)
    {
        if (session.HasValue)
        {
            var decision = await authorization.AuthorizeAsync(actor, session.Value, code, scope, ct);
            if (!decision.Allowed) throw new IamException(decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", ErrorKind.Forbidden);
            return;
        }
        // Acceptance revalidates the original grantor's current authority, not their login session.
        // MFA was enforced when the invitation was issued/resend; grantor need not stay logged in for seven days.
        var account = await accounts.FindAccountAsync(actor, ct);
        if (account?.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null) throw new IamException("INVITATION_NO_LONGER_AUTHORIZED", ErrorKind.Forbidden);
        var now = clock.GetUtcNow();
        foreach (var path in await store.PathsAsync(actor, now, ct))
            if (path.Permission.Code == code && ScopeRules.Effective(path, actor, now) && path.Scopes.Contains(scope.Type) &&
                await rules.CoversAsync(path.Role, new(path.Assignment.TargetScopeType, path.Assignment.TargetScopeId), scope, ct)) return;
        throw new IamException("INVITATION_NO_LONGER_AUTHORIZED", ErrorKind.Forbidden);
    }
}
