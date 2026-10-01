using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization;

/// <summary>Separates role ownership from assignment coverage and permits inheritance only with authoritative relationship evidence.</summary>
/// <remarks>Tenant IDs belong to Platform/Tenant; company and unit IDs belong to Company/Membership. UUID equality alone
/// cannot prove UNIT-to-TENANT membership, and no IAM code may query those services' databases.</remarks>
public sealed class ScopeRules(IScopeRelationshipValidator relationships)
{
    public static bool Effective(AuthorizationPath path, Guid accountId, DateTimeOffset now) =>
        path.Assignment.AccountId == accountId && path.Assignment.RoleId == path.Role.RoleId &&
        path.Assignment.Status == RoleAssignmentStatus.ACTIVE && path.Assignment.RevokedAt == null &&
        path.Assignment.EffectiveFrom <= now && (path.Assignment.ExpiresAt == null || path.Assignment.ExpiresAt > now) &&
        path.Role.Status == RoleStatus.ACTIVE && path.Permission.Status == PermissionStatus.ACTIVE;
    public static bool Valid(Scope scope) => Enum.IsDefined(scope.Type) && (scope.Type == ScopeType.PLATFORM ? scope.Id is null : scope.Id is { } id && id != Guid.Empty);
    public static void Validate(Scope scope) { if (!Valid(scope)) throw new IamException("INVALID_ASSIGNMENT_SCOPE"); }
    public static Scope Owner(Role role) => new(role.OwnerScopeType switch
    { OwnerScopeType.PLATFORM => ScopeType.PLATFORM, OwnerScopeType.TENANT => ScopeType.TENANT, OwnerScopeType.COMPANY => ScopeType.COMPANY, _ => (ScopeType)(-1) }, role.OwnerScopeId);
    public static bool SystemCompatible(string code, Scope scope) => Valid(scope) && code switch
    { "SUPER_ADMIN" => scope.Type == ScopeType.PLATFORM, "ASSOCIATION_ADMIN" => scope.Type == ScopeType.TENANT,
      "BUSINESS_OWNER" => scope.Type == ScopeType.COMPANY, _ => false };
    public async Task<bool> CompatibleAsync(Role role, Scope target, CancellationToken ct)
    {
        if (!Valid(target)) return false;
        if (role.RoleType == RoleType.SYSTEM) return role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId is null && SystemCompatible(role.Code, target);
        if (role.RoleType != RoleType.CUSTOM || role.OwnerScopeId is null || role.OwnerScopeId == Guid.Empty) return false;
        if (role.OwnerScopeType == OwnerScopeType.COMPANY) return target.Type == ScopeType.COMPANY && target.Id == role.OwnerScopeId;
        if (role.OwnerScopeType != OwnerScopeType.TENANT) return false;
        return target.Type == ScopeType.TENANT ? target.Id == role.OwnerScopeId : target.Type == ScopeType.UNIT &&
            await relationships.IsUnitWithinTenantAsync(target.Id!.Value, role.OwnerScopeId.Value, ct);
    }
    public async Task<bool> CoversAsync(Role role, Scope assignment, Scope requested, CancellationToken ct)
    {
        if (!Valid(assignment) || !Valid(requested)) return false;
        // Direct UNIT grants were validated when created. Exact-unit evaluation needs no external inheritance query.
        var validRole = role.RoleType == RoleType.CUSTOM && role.OwnerScopeType == OwnerScopeType.TENANT &&
            role.OwnerScopeId is not null && role.OwnerScopeId != Guid.Empty && assignment.Type == ScopeType.UNIT;
        if (!validRole && !await CompatibleAsync(role, assignment, ct)) return false;
        if (role.RoleType == RoleType.SYSTEM && role.Code == "SUPER_ADMIN" && assignment.Type == ScopeType.PLATFORM) return true;
        if (assignment.Type == requested.Type) return assignment.Id == requested.Id;
        return assignment.Type == ScopeType.TENANT && requested.Type == ScopeType.UNIT &&
            await relationships.IsUnitWithinTenantAsync(requested.Id!.Value, assignment.Id!.Value, ct);
    }
    public static string RoleCode(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalized) || normalized.Length > 100 || normalized.Any(c => !(c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')))
            throw new IamException("INVALID_ROLE_CODE");
        if (IamAuthorizationCatalog.SystemRoles.Contains(normalized)) throw new IamException("RESERVED_ROLE_CODE");
        return normalized;
    }
    public static void Version(long actual, long? expected)
    {
        if (expected is null || expected < 0) throw new IamException("VERSION_REQUIRED");
        if (actual != expected) throw new IamException("CONCURRENCY_CONFLICT", ErrorKind.Conflict);
    }
    public static void Pagination(int page, int size)
    { if (page < 1 || page > 100000 || size < 1 || size > 100) throw new IamException("INVALID_PAGINATION"); }
    public static RoleView View(Role role) => new(role.RoleId, role.Code, role.Name, role.Description, role.RoleType.ToString(), role.OwnerScopeType, role.OwnerScopeId, role.Status.ToString(), role.Version);
    public static AssignmentView View(AccountRoleAssignment assignment) => new(assignment.AssignmentId, assignment.AccountId, assignment.RoleId,
        assignment.TargetScopeType, assignment.TargetScopeId, assignment.Status.ToString(), assignment.EffectiveFrom, assignment.ExpiresAt,
        assignment.RevokedAt, assignment.RevokedByAccountId, assignment.RevokeReason, assignment.GrantSourceType.ToString(), assignment.Version);
}
