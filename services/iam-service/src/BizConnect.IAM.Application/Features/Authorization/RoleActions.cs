using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization;

/// <summary>Authority checks, delegation rules and audit events the custom role and assignment use cases share.</summary>
/// <remarks>Definition ownership determines who may edit a role; assignment target determines where a subject may use it.
/// RBAC serialization keeps authority checks, duplicate detection and Outbox writes in one transaction. System roles remain immutable here.</remarks>
public sealed class RoleActions(IAuthorizationStore store, IAccountLifecycleStore accounts,
    IScopedAuthorizationService authorization, ICurrentAccount current, TimeProvider clock)
{
    public Guid Actor => current.IsAuthenticated ? current.AccountId : throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
    public async Task RequireAsync(string permission, Scope scope, CancellationToken ct, bool hidden = false)
    {
        ScopeRules.Validate(scope);
        var decision = await authorization.AuthorizeAsync(Actor, current.SessionId, permission, scope, ct);
        if (!decision.Allowed) throw new IamException(hidden ? "RESOURCE_NOT_FOUND" : decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", hidden ? ErrorKind.NotFound : ErrorKind.Forbidden);
    }
    public async Task<Role> RequireRoleAsync(Guid id, string permission, CancellationToken ct, bool mutation = true)
    {
        var role = await store.RoleAsync(id, ct) ?? throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
        // Read authority first prevents leaking a role in another tenant through immutability errors.
        await RequireAsync("iam.roles.read", ScopeRules.Owner(role), ct, true);
        if (mutation && role.RoleType != RoleType.CUSTOM) throw new IamException("SYSTEM_ROLE_IMMUTABLE", ErrorKind.Forbidden);
        await RequireAsync(permission, ScopeRules.Owner(role), ct);
        return role;
    }
    public async Task<string> UniqueCodeAsync(string code, Role role, CancellationToken ct)
    {
        var candidate = code;
        for (var n = 2; await store.RoleCodeExistsAsync(candidate, role.OwnerScopeType, role.OwnerScopeId, ct); n++)
        {
            if (n > 999) throw new IamException("ROLE_CODE_ALREADY_EXISTS", ErrorKind.Conflict);
            candidate = $"{code}_{n}";
        }
        return candidate;
    }
    public async Task ValidateDelegationAsync(IReadOnlyList<PermissionView> permissions, Scope owner, CancellationToken ct)
    {
        foreach (var permission in permissions)
        {
            if (permission.Status != "ACTIVE" || !ScopeRules.CustomDelegable(permission)) throw new IamException("PERMISSION_NOT_ASSIGNABLE", ErrorKind.Forbidden);
            if (!permission.AllowedScopes.Contains(owner.Type)) throw new IamException("PERMISSION_SCOPE_MISMATCH");
            await RequireAsync(permission.Code, owner, ct);
        }
    }
    public static Scope Owner(OwnerScopeType type, Guid? id) => new(type switch { OwnerScopeType.PLATFORM => ScopeType.PLATFORM, OwnerScopeType.TENANT => ScopeType.TENANT, OwnerScopeType.COMPANY => ScopeType.COMPANY, _ => (ScopeType)(-1) }, id);
    /// <summary>Trimmed, with repeated spaces collapsed, so "Nhân sự  sự kiện" and "Nhân sự sự kiện" are one name.</summary>
    public static string Name(string? value)
    {
        var name = string.Join(' ', (value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return name.Length is 0 or > 150 ? throw new IamException("INVALID_ROLE_NAME") : name;
    }
    /// <summary>Role names are unique within their association (case-insensitive); other associations may reuse them.</summary>
    public async Task RequireUniqueNameAsync(Role role, string name, CancellationToken ct)
    {
        if (await store.RoleNameTakenAsync(name, role.OwnerScopeType, role.OwnerScopeId, role.RoleId, ct))
            throw new IamException("ROLE_NAME_ALREADY_EXISTS", ErrorKind.Conflict);
    }
    /// <summary>The checks of a permission replacement: at most 100 distinct catalog codes the caller may delegate.</summary>
    public async Task<string[]> PermissionCodesAsync(IReadOnlyList<string>? requested, Role role, CancellationToken ct)
    {
        if (requested is null || requested.Count > 100 || requested.Any(string.IsNullOrWhiteSpace)) throw new IamException("INVALID_PERMISSIONS");
        var codes = requested.Select(x => x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (codes.Length != requested.Count) throw new IamException("DUPLICATE_PERMISSION_CODE");
        var permissions = (await store.PermissionsAsync(ct)).Where(p => codes.Contains(p.Code)).ToArray();
        if (permissions.Length != codes.Length) throw new IamException("INVALID_PERMISSIONS");
        await ValidateDelegationAsync(permissions, ScopeRules.Owner(role), ct);
        foreach (var target in await store.AssignedScopesAsync(role.RoleId, ct))
            if (permissions.Any(p => !p.AllowedScopes.Contains(target))) throw new IamException("PERMISSION_SCOPE_MISMATCH");
        return codes;
    }
    public static string? Description(string? value) => value?.Length > 2000 ? throw new IamException("INVALID_ROLE_DESCRIPTION") : value?.Trim();
    public static string? Reason(string? value) => value?.Length > 500 || value?.Any(char.IsControl) == true ? throw new IamException("INVALID_REVOKE_REASON") : value?.Trim();
    internal static AccountRoleAssignment NewAssignment(Guid account, Guid role, Scope scope, DateTimeOffset? effective, DateTimeOffset? expires, RoleGrantSourceType source, Guid? sourceId, DateTimeOffset now)
    {
        var from = effective?.ToUniversalTime() ?? now; var until = expires?.ToUniversalTime();
        if (until <= from || until <= now) throw new IamException("INVALID_ASSIGNMENT_DATES");
        return new() { AssignmentId = Guid.NewGuid(), AccountId = account, RoleId = role, TargetScopeType = scope.Type, TargetScopeId = scope.Id,
            Status = RoleAssignmentStatus.ACTIVE, GrantSourceType = source, GrantSourceId = sourceId, EffectiveFrom = from, ExpiresAt = until, CreatedAt = now };
    }
    public void Event(string type, string aggregate, Guid id, object payload) => accounts.AddEvent(new OutboxMessage
    { EventId = Guid.NewGuid(), EventType = type, AggregateType = aggregate, AggregateId = id, PayloadVersion = 1,
        Payload = JsonSerializer.SerializeToDocument(payload), OccurredAt = clock.GetUtcNow() });
}
