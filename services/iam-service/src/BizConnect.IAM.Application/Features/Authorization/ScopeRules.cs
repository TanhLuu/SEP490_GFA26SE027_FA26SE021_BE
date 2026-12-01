using System.Globalization;
using System.Text;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization;

/// <summary>Separates role ownership from assignment coverage: a grant covers exactly its own target scope.</summary>
/// <remarks>Tenant IDs belong to Platform/Tenant and company IDs to Company/Membership; no IAM code may query those services' databases.</remarks>
public sealed class ScopeRules
{
    public async Task RequireAssociationAdminAsync(IAuthorizationStore store, Guid actor, Scope target,
        DateTimeOffset now, CancellationToken ct, bool hidden = false)
    {
        Validate(target);
        foreach (var path in await store.PathsAsync(actor, now, ct))
            if (path.Role.RoleType == RoleType.SYSTEM && path.Role.Code == "ASSOCIATION_ADMIN"
                && path.Assignment.TargetScopeType == ScopeType.TENANT
                && Effective(path, actor, now)
                && await CoversAsync(path.Role,
                    new(path.Assignment.TargetScopeType, path.Assignment.TargetScopeId), target, ct)) return;
        throw new IamException(hidden ? "RESOURCE_NOT_FOUND" : "ASSOCIATION_ADMIN_REQUIRED",
            hidden ? ErrorKind.NotFound : ErrorKind.Forbidden);
    }
    public static bool AdministrationPermission(string code) => code is
        "iam.permissions.read" or "iam.roles.read" or "iam.roles.manage" or
        "iam.role_permissions.manage" or "iam.role_assignments.read" or "iam.role_assignments.manage" or
        // The audit log watches the staff themselves; its exports (and report exports) stay with the administrator.
        "INSIGHTS_AUDIT_READ" or "INSIGHTS_EXPORT" or
        // Renewing or changing the platform plan commits the association to pay BizConnect.
        "TENANT_SUBSCRIPTION_MANAGE";
    // Persisted catalog flags also seed AA's system grants. Product policy reserves staff/role administration
    // to SYSTEM SA/AA, including reads; legacy CUSTOM mappings must never make it effective.
    public static bool CustomDelegable(PermissionView permission) => permission.IsCustomAssignable && !AdministrationPermission(permission.Code);
    public static bool Effective(AuthorizationPath path, Guid accountId, DateTimeOffset now) =>
        path.Assignment.AccountId == accountId && path.Assignment.RoleId == path.Role.RoleId &&
        path.Assignment.Status == RoleAssignmentStatus.ACTIVE && path.Assignment.RevokedAt == null &&
        path.Assignment.EffectiveFrom <= now && (path.Assignment.ExpiresAt == null || path.Assignment.ExpiresAt > now) &&
        path.Role.Status == RoleStatus.ACTIVE && path.Permission.Status == PermissionStatus.ACTIVE &&
        (path.Role.RoleType != RoleType.CUSTOM || path.Permission.IsCustomAssignable) &&
        (!AdministrationPermission(path.Permission.Code) ||
            path.Role.RoleType == RoleType.SYSTEM && path.Role.Code is "SUPER_ADMIN" or "ASSOCIATION_ADMIN");
    public static bool Valid(Scope scope) => Enum.IsDefined(scope.Type) && (scope.Type == ScopeType.PLATFORM ? scope.Id is null : scope.Id is { } id && id != Guid.Empty);
    public static void Validate(Scope scope) { if (!Valid(scope)) throw new IamException("INVALID_ASSIGNMENT_SCOPE"); }
    public static Scope Owner(Role role) => new(role.OwnerScopeType switch
    { OwnerScopeType.PLATFORM => ScopeType.PLATFORM, OwnerScopeType.TENANT => ScopeType.TENANT, OwnerScopeType.COMPANY => ScopeType.COMPANY, _ => (ScopeType)(-1) }, role.OwnerScopeId);
    public static bool SystemCompatible(string code, Scope scope) => Valid(scope) && code switch
    { "SUPER_ADMIN" => scope.Type == ScopeType.PLATFORM, "ASSOCIATION_ADMIN" => scope.Type == ScopeType.TENANT,
      "BUSINESS_OWNER" => scope.Type == ScopeType.COMPANY, _ => false };
    public Task<bool> CompatibleAsync(Role role, Scope target, CancellationToken ct) => Task.FromResult(Compatible(role, target));
    private static bool Compatible(Role role, Scope target)
    {
        if (!Valid(target)) return false;
        if (role.RoleType == RoleType.SYSTEM) return role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId is null && SystemCompatible(role.Code, target);
        if (role.RoleType != RoleType.CUSTOM || role.OwnerScopeId is null || role.OwnerScopeId == Guid.Empty) return false;
        // COMPANY remains the fixed BUSINESS_OWNER assignment scope, never a CUSTOM owner or staff target.
        return role.OwnerScopeType == OwnerScopeType.TENANT && target.Type == ScopeType.TENANT && target.Id == role.OwnerScopeId;
    }
    public Task<bool> CoversAsync(Role role, Scope assignment, Scope requested, CancellationToken ct)
    {
        if (!Valid(assignment) || !Valid(requested) || !Compatible(role, assignment)) return Task.FromResult(false);
        if (role.RoleType == RoleType.SYSTEM && role.Code == "SUPER_ADMIN" && assignment.Type == ScopeType.PLATFORM) return Task.FromResult(true);
        return Task.FromResult(assignment.Type == requested.Type && assignment.Id == requested.Id);
    }
    public static string RoleCode(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalized) || normalized.Length > 100 || normalized.Any(c => !(c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')))
            throw new IamException("INVALID_ROLE_CODE");
        if (IamAuthorizationCatalog.SystemRoles.Contains(normalized)) throw new IamException("RESERVED_ROLE_CODE");
        return normalized;
    }
    /// <summary>Code derived from a Vietnamese role name: accents removed, upper case, words joined by underscores.</summary>
    public static string RoleCodeFromName(string name)
    {
        var folded = new string(name.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray())
            .Replace('đ', 'd').Replace('Đ', 'D').ToUpperInvariant();
        var code = new string(folded.Select(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' ? c : '_').ToArray());
        code = string.Join('_', code.Split('_', StringSplitOptions.RemoveEmptyEntries));
        if (code.Length > 90) code = code[..90].TrimEnd('_');
        return code.Length == 0 ? "VAI_TRO" : IamAuthorizationCatalog.SystemRoles.Contains(code) ? $"VAI_TRO_{code}" : code;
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
