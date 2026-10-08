using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization;

public sealed record Scope(ScopeType Type, Guid? Id);
public sealed record AuthorizationDecision(bool Allowed, string Reason);
public sealed record EffectiveRole(string Code, string Type);
public sealed record EffectivePermissions(ScopeType ScopeType, Guid? ScopeId, IReadOnlyList<EffectiveRole> Roles,
    IReadOnlyList<string> Permissions, bool MfaVerified);
public sealed record PermissionView(string Code, string Name, string? Description, string ServiceName,
    bool IsCustomAssignable, IReadOnlyList<ScopeType> AllowedScopes, string Status);
public sealed record RoleView(Guid RoleId, string Code, string Name, string? Description, string RoleType,
    OwnerScopeType OwnerScopeType, Guid? OwnerScopeId, string Status, long Version);
public sealed record AssignmentView(Guid AssignmentId, Guid AccountId, Guid RoleId, ScopeType TargetScopeType,
    Guid? TargetScopeId, string Status, DateTimeOffset EffectiveFrom, DateTimeOffset? ExpiresAt,
    DateTimeOffset? RevokedAt, Guid? RevokedByAccountId, string? RevokeReason, string GrantSourceType, long Version);
public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int Total);
public sealed class CreateRoleRequest
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public OwnerScopeType OwnerScopeType { get; init; }
    public Guid? OwnerScopeId { get; init; }
}
public class VersionRequest { public long? Version { get; init; } }
public sealed class UpdateRoleRequest : VersionRequest
{
    public string Name { get; init; } = "";
    public string? Description { get; init; }
}
public sealed class RolePermissionsRequest : VersionRequest { public List<string> PermissionCodes { get; init; } = new(); }
public sealed class GrantRoleRequest
{
    public Guid AccountId { get; init; }
    public Guid RoleId { get; init; }
    public ScopeType TargetScopeType { get; init; }
    public Guid? TargetScopeId { get; init; }
    public DateTimeOffset? EffectiveFrom { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
}
public sealed class RevokeRoleRequest : VersionRequest { public string? Reason { get; init; } }
/// <summary>Trusted internal command. External event adapters map fixed contracts to this type; never deserialize frontend input into it.</summary>
public sealed record SystemRoleGrant(Guid AccountId, string RoleCode, ScopeType TargetScopeType,
    Guid? TargetScopeId, RoleGrantSourceType Source, Guid? SourceId = null,
    DateTimeOffset? EffectiveFrom = null, DateTimeOffset? ExpiresAt = null);
public sealed record PermissionDefinition(string Code, bool CustomAssignable, params ScopeType[] Scopes);

public static class IamAuthorizationCatalog
{
    public static readonly IReadOnlyList<string> SystemRoles = Array.AsReadOnly(new[] { "SUPER_ADMIN", "ASSOCIATION_ADMIN", "BUSINESS_OWNER" });
    public static readonly IReadOnlyList<PermissionDefinition> Permissions = Array.AsReadOnly(new[]
    {
        new PermissionDefinition("iam.permissions.read", true, ScopeType.PLATFORM, ScopeType.TENANT, ScopeType.COMPANY),
        new PermissionDefinition("iam.roles.read", true, ScopeType.PLATFORM, ScopeType.TENANT, ScopeType.COMPANY),
        new PermissionDefinition("iam.roles.manage", true, ScopeType.TENANT),
        new PermissionDefinition("iam.role_permissions.manage", true, ScopeType.TENANT),
        new PermissionDefinition("iam.role_assignments.read", true, ScopeType.PLATFORM, ScopeType.TENANT, ScopeType.UNIT, ScopeType.COMPANY),
        new PermissionDefinition("iam.role_assignments.manage", true, ScopeType.TENANT, ScopeType.UNIT),
        new PermissionDefinition("iam.access_invitations.read", true, ScopeType.TENANT, ScopeType.UNIT),
        new PermissionDefinition("iam.access_invitations.manage", true, ScopeType.TENANT, ScopeType.UNIT),
        new PermissionDefinition("iam.accounts.read", false, ScopeType.PLATFORM),
        new PermissionDefinition("iam.accounts.manage", false, ScopeType.PLATFORM),
        new PermissionDefinition("iam.sessions.force_revoke", false, ScopeType.PLATFORM),
        new PermissionDefinition("TENANT_PROFILE_READ", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_PROFILE_UPDATE", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_BRANDING_READ", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_BRANDING_UPDATE", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SETTING_READ", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SETTING_UPDATE", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_FEATURE_READ", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_FEATURE_CONFIGURE", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_QUOTA_READ", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_USAGE_READ", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SUBSCRIPTION_READ", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SUBSCRIPTION_MANAGE", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SUPPORT_READ", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SUPPORT_CREATE", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SUPPORT_CANCEL", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_EXPORT_READ", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_EXPORT_REQUEST", true, ScopeType.TENANT),
        new PermissionDefinition("INSIGHTS_REPORT_READ", true, ScopeType.PLATFORM, ScopeType.TENANT),
        new PermissionDefinition("INSIGHTS_AUDIT_READ", true, ScopeType.PLATFORM, ScopeType.TENANT),
        new PermissionDefinition("INSIGHTS_FINANCIAL_READ", true, ScopeType.PLATFORM, ScopeType.TENANT),
        new PermissionDefinition("INSIGHTS_EXPORT", true, ScopeType.PLATFORM, ScopeType.TENANT),
        new PermissionDefinition("B2B_OPPORTUNITY_MANAGE", true, ScopeType.TENANT),
        new PermissionDefinition("B2B_INTRODUCTION_MANAGE", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_CONTENT_READ", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_CONTENT_MANAGE", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_SURVEY_READ", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_SURVEY_MANAGE", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_SURVEY_RESPOND", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_VOTING_READ", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_VOTING_MANAGE", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_VOTING_CAST", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_READ", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_MANAGE", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_REGISTER", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_CHECKIN", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_ATTENDANCE_READ", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_AI_PLAN", true, ScopeType.TENANT)
    });
}
