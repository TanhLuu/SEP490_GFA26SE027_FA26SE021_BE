using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization;

/// <summary>Manages custom role definitions and scoped assignments with live delegation checks and optimistic versions.</summary>
/// <remarks>Definition ownership determines who may edit a role; assignment target determines where a subject may use it.
/// RBAC serialization keeps authority checks, duplicate detection and Outbox writes in one transaction. System roles remain immutable here.</remarks>
public sealed class RoleManagementService(IAuthorizationStore store, IAccountLifecycleStore accounts,
    IScopedAuthorizationService authorization, ICurrentAccount current, ScopeRules rules, TimeProvider clock)
{
    private Guid Actor => current.IsAuthenticated ? current.AccountId : throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
    private async Task RequireAsync(string permission, Scope scope, CancellationToken ct, bool hidden = false)
    {
        ScopeRules.Validate(scope);
        var decision = await authorization.AuthorizeAsync(Actor, current.SessionId, permission, scope, ct);
        if (!decision.Allowed) throw new IamException(hidden ? "RESOURCE_NOT_FOUND" : decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", hidden ? ErrorKind.NotFound : ErrorKind.Forbidden);
    }
    private async Task<Role> RequireRoleAsync(Guid id, string permission, CancellationToken ct, bool mutation = true)
    {
        var role = await store.RoleAsync(id, ct) ?? throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
        // Read authority first prevents leaking a role in another tenant through immutability errors.
        await RequireAsync("iam.roles.read", ScopeRules.Owner(role), ct, true);
        if (mutation && role.RoleType != RoleType.CUSTOM) throw new IamException("SYSTEM_ROLE_IMMUTABLE", ErrorKind.Forbidden);
        await RequireAsync(permission, ScopeRules.Owner(role), ct);
        return role;
    }
    public Task<RoleView> CreateAsync(CreateRoleRequest request, CancellationToken ct = default) => store.TransactionAsync(async cancel =>
    {
        var role = new Role { RoleId = Guid.NewGuid(), Code = ScopeRules.RoleCode(request.Code), Name = Name(request.Name),
            Description = Description(request.Description), RoleType = RoleType.CUSTOM, OwnerScopeType = request.OwnerScopeType,
            OwnerScopeId = request.OwnerScopeId, Status = RoleStatus.ACTIVE, CreatedAt = clock.GetUtcNow(), UpdatedAt = clock.GetUtcNow(), CreatedByAccountId = Actor };
        if (role.OwnerScopeType != OwnerScopeType.TENANT) throw new IamException("INVALID_ROLE_OWNER_SCOPE");
        // PLATFORM SUPER_ADMIN coverage may authorize this Tenant, but the definition still belongs to that Tenant.
        await RequireAsync("iam.roles.manage", ScopeRules.Owner(role), cancel);
        if (await store.RoleCodeExistsAsync(role.Code, role.OwnerScopeType, role.OwnerScopeId, cancel)) throw new IamException("ROLE_CODE_ALREADY_EXISTS", ErrorKind.Conflict);
        store.Add(role);
        Event("CustomRoleCreated", "Role", role.RoleId, new { role.RoleId, role.Code, role.OwnerScopeType, role.OwnerScopeId, ActorId = Actor });
        return ScopeRules.View(role);
    }, ct);
    public async Task<Page<RoleView>> ListAsync(OwnerScopeType type, Guid? id, int page = 1, int size = 20, CancellationToken ct = default)
    {
        ScopeRules.Pagination(page, size);
        if (type == OwnerScopeType.COMPANY) throw new IamException("INVALID_ROLE_OWNER_SCOPE");
        await RequireAsync("iam.roles.read", Owner(type, id), ct);
        return await store.RolesAsync(type, id, page, size, ct);
    }
    public async Task<RoleView> GetAsync(Guid id, CancellationToken ct = default) => ScopeRules.View(await RequireRoleAsync(id, "iam.roles.read", ct, false));
    public async Task<IReadOnlyList<PermissionView>> GetRolePermissionsAsync(Guid id, CancellationToken ct = default)
    { await RequireRoleAsync(id, "iam.roles.read", ct, false); return await store.RolePermissionsAsync(id, ct); }
    public Task<RoleView> UpdateAsync(Guid id, UpdateRoleRequest request, CancellationToken ct = default) => store.TransactionAsync(async cancel =>
    {
        var role = await RequireRoleAsync(id, "iam.roles.manage", cancel);
        ScopeRules.Version(role.Version, request.Version);
        role.Name = Name(request.Name); role.Description = Description(request.Description); store.Touch(role, clock.GetUtcNow());
        Event("CustomRoleUpdated", "Role", id, new { RoleId = id, ActorId = Actor, role.OwnerScopeType, role.OwnerScopeId });
        return ScopeRules.View(role) with { Version = role.Version + 1 };
    }, ct);
    public Task<RoleView> SetActiveAsync(Guid id, VersionRequest request, bool active, CancellationToken ct = default) => store.TransactionAsync(async cancel =>
    {
        var role = await RequireRoleAsync(id, "iam.roles.manage", cancel);
        ScopeRules.Version(role.Version, request.Version);
        // Reactivation delegates all permissions again; do not allow restoration of stronger authority.
        if (active) await ValidateDelegationAsync(await store.RolePermissionsAsync(id, cancel), ScopeRules.Owner(role), cancel);
        role.Status = active ? RoleStatus.ACTIVE : RoleStatus.INACTIVE; store.Touch(role, clock.GetUtcNow());
        Event(active ? "CustomRoleActivated" : "CustomRoleDeactivated", "Role", id, new { RoleId = id, ActorId = Actor, role.OwnerScopeType, role.OwnerScopeId });
        return ScopeRules.View(role) with { Version = role.Version + 1 };
    }, ct);
    public Task<RoleView> ReplacePermissionsAsync(Guid id, RolePermissionsRequest request, CancellationToken ct = default) => store.TransactionAsync(async cancel =>
    {
        var role = await RequireRoleAsync(id, "iam.role_permissions.manage", cancel);
        ScopeRules.Version(role.Version, request.Version);
        if (request.PermissionCodes is null || request.PermissionCodes.Count > 100 || request.PermissionCodes.Any(string.IsNullOrWhiteSpace)) throw new IamException("INVALID_PERMISSIONS");
        var codes = request.PermissionCodes.Select(x => x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (codes.Length != request.PermissionCodes.Count) throw new IamException("DUPLICATE_PERMISSION_CODE");
        var permissions = (await store.PermissionsAsync(cancel)).Where(p => codes.Contains(p.Code)).ToArray();
        if (permissions.Length != codes.Length) throw new IamException("INVALID_PERMISSIONS");
        await ValidateDelegationAsync(permissions, ScopeRules.Owner(role), cancel);
        foreach (var target in await store.AssignedScopesAsync(id, cancel))
            if (permissions.Any(p => !p.AllowedScopes.Contains(target))) throw new IamException("PERMISSION_SCOPE_MISMATCH");
        await store.ReplacePermissionsAsync(role, codes, Actor, clock.GetUtcNow(), cancel);
        Event("RolePermissionsChanged", "Role", id, new { RoleId = id, ActorId = Actor, role.OwnerScopeType, role.OwnerScopeId, PermissionCodes = codes });
        return ScopeRules.View(role) with { Version = role.Version + 1 };
    }, ct);
    public async Task<IReadOnlyList<PermissionView>> PermissionsAsync(Scope scope, CancellationToken ct = default)
    {
        await RequireAsync("iam.permissions.read", scope, ct);
        var permissions = await store.PermissionsAsync(ct);
        if (scope.Type == ScopeType.PLATFORM) return permissions;
        return permissions.Where(p => p.Status == "ACTIVE" && ScopeRules.CustomDelegable(p) && p.AllowedScopes.Contains(scope.Type)).ToArray();
    }
    public async Task<EffectivePermissions> EffectiveAsync(Scope scope, CancellationToken ct = default)
    { ScopeRules.Validate(scope); return await authorization.EffectiveAsync(Actor, current.SessionId, scope, ct); }
    public Task<AssignmentView> GrantAsync(GrantRoleRequest request, CancellationToken ct = default) => store.TransactionAsync(async cancel =>
    {
        var scope = new Scope(request.TargetScopeType, request.TargetScopeId);
        await RequireAsync("iam.role_assignments.manage", scope, cancel);
        await rules.RequireAssociationAdminAsync(store, Actor, scope, clock.GetUtcNow(), cancel);
        var role = await RequireRoleAsync(request.RoleId, "iam.role_assignments.manage", cancel);
        if (role.Status != RoleStatus.ACTIVE) throw new IamException("ROLE_INACTIVE");
        if (!await rules.CompatibleAsync(role, scope, cancel)) throw new IamException("INVALID_ASSIGNMENT_SCOPE");
        var permissions = await store.RolePermissionsAsync(role.RoleId, cancel);
        await ValidateDelegationAsync(permissions, ScopeRules.Owner(role), cancel);
        foreach (var permission in permissions)
        {
            if (!permission.AllowedScopes.Contains(scope.Type)) throw new IamException("PERMISSION_SCOPE_MISMATCH");
            await RequireAsync(permission.Code, scope, cancel);
        }
        var account = await accounts.LockAccountAsync(request.AccountId, cancel);
        if (account is null) throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        if (account.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null) throw new IamException("ACCOUNT_NOT_ELIGIBLE");
        await ActiveRoleAssignmentPolicy.CheckAsync(store, request.AccountId, clock.GetUtcNow(), cancel);
        var assignment = NewAssignment(request.AccountId, request.RoleId, scope, request.EffectiveFrom, request.ExpiresAt, RoleGrantSourceType.MANUAL, null, clock.GetUtcNow());
        store.Add(assignment);
        Event("RoleAssignmentGranted", "AccountRoleAssignment", assignment.AssignmentId, new { assignment.AssignmentId, assignment.AccountId, assignment.RoleId, assignment.TargetScopeType, assignment.TargetScopeId, ActorId = Actor, assignment.GrantSourceType, assignment.EffectiveFrom, assignment.ExpiresAt });
        return ScopeRules.View(assignment);
    }, ct);
    public async Task<Page<AssignmentView>> AssignmentsAsync(Scope scope, Guid? accountId, Guid? roleId, RoleAssignmentStatus? status, int page = 1, int size = 20, CancellationToken ct = default)
    {
        ScopeRules.Pagination(page, size);
        if (status.HasValue && !Enum.IsDefined(status.Value)) throw new IamException("INVALID_ASSIGNMENT_STATUS");
        await RequireAsync("iam.role_assignments.read", scope, ct);
        return await store.AssignmentsAsync(scope, accountId, roleId, status, page, size, ct);
    }
    public Task<AssignmentView> RevokeAsync(Guid id, RevokeRoleRequest request, CancellationToken ct = default) => store.TransactionAsync(async cancel =>
    {
        var assignment = await store.AssignmentAsync(id, cancel) ?? throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
        var scope = new Scope(assignment.TargetScopeType, assignment.TargetScopeId);
        await RequireAsync("iam.role_assignments.read", scope, cancel, true);
        await rules.RequireAssociationAdminAsync(store, Actor, scope, clock.GetUtcNow(), cancel, true);
        await RequireAsync("iam.role_assignments.manage", scope, cancel);
        await RequireRoleAsync(assignment.RoleId, "iam.role_assignments.manage", cancel);
        ScopeRules.Version(assignment.Version, request.Version);
        if (assignment.Status == RoleAssignmentStatus.REVOKED) return ScopeRules.View(assignment);
        assignment.Status = RoleAssignmentStatus.REVOKED; assignment.RevokedAt = clock.GetUtcNow();
        assignment.RevokedByAccountId = Actor; assignment.RevokeReason = Reason(request.Reason);
        Event("RoleAssignmentRevoked", "AccountRoleAssignment", id, new { assignment.AssignmentId, assignment.AccountId, assignment.RoleId, assignment.TargetScopeType, assignment.TargetScopeId, ActorId = Actor, assignment.RevokeReason });
        return ScopeRules.View(assignment) with { Version = assignment.Version + 1 };
    }, ct);
    private async Task ValidateDelegationAsync(IReadOnlyList<PermissionView> permissions, Scope owner, CancellationToken ct)
    {
        foreach (var permission in permissions)
        {
            if (permission.Status != "ACTIVE" || !ScopeRules.CustomDelegable(permission)) throw new IamException("PERMISSION_NOT_ASSIGNABLE", ErrorKind.Forbidden);
            if (!permission.AllowedScopes.Contains(owner.Type)) throw new IamException("PERMISSION_SCOPE_MISMATCH");
            await RequireAsync(permission.Code, owner, ct);
        }
    }
    private static Scope Owner(OwnerScopeType type, Guid? id) => new(type switch { OwnerScopeType.PLATFORM => ScopeType.PLATFORM, OwnerScopeType.TENANT => ScopeType.TENANT, OwnerScopeType.COMPANY => ScopeType.COMPANY, _ => (ScopeType)(-1) }, id);
    private static string Name(string? value) => string.IsNullOrWhiteSpace(value) || value.Trim().Length > 150 ? throw new IamException("INVALID_ROLE_NAME") : value.Trim();
    private static string? Description(string? value) => value?.Length > 2000 ? throw new IamException("INVALID_ROLE_DESCRIPTION") : value?.Trim();
    public static string? Reason(string? value) => value?.Length > 500 || value?.Any(char.IsControl) == true ? throw new IamException("INVALID_REVOKE_REASON") : value?.Trim();
    internal static AccountRoleAssignment NewAssignment(Guid account, Guid role, Scope scope, DateTimeOffset? effective, DateTimeOffset? expires, RoleGrantSourceType source, Guid? sourceId, DateTimeOffset now)
    {
        var from = effective?.ToUniversalTime() ?? now; var until = expires?.ToUniversalTime();
        if (until <= from || until <= now) throw new IamException("INVALID_ASSIGNMENT_DATES");
        return new() { AssignmentId = Guid.NewGuid(), AccountId = account, RoleId = role, TargetScopeType = scope.Type, TargetScopeId = scope.Id,
            Status = RoleAssignmentStatus.ACTIVE, GrantSourceType = source, GrantSourceId = sourceId, EffectiveFrom = from, ExpiresAt = until, CreatedAt = now };
    }
    private void Event(string type, string aggregate, Guid id, object payload) => accounts.AddEvent(new OutboxMessage
    { EventId = Guid.NewGuid(), EventType = type, AggregateType = aggregate, AggregateId = id, PayloadVersion = 1,
        Payload = JsonSerializer.SerializeToDocument(payload), OccurredAt = clock.GetUtcNow(), Status = OutboxMessageStatus.PENDING });
}
