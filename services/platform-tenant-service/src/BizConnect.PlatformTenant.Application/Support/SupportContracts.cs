using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Support;

public static class SupportAccessScopes
{
    public const string TenantProfileRead = "TENANT_PROFILE_READ";
    public const string TenantSettingsRead = "TENANT_SETTINGS_READ";
    public const string TenantSupportDiagnostics = "TENANT_SUPPORT_DIAGNOSTICS";

    public static bool IsSupported(string scopeCode) => scopeCode is
        TenantProfileRead or TenantSettingsRead or TenantSupportDiagnostics;
}

public sealed record CreateSupportRequest(
    string Category,
    string Subject,
    string Description);

public sealed record CreateSupportAccessGrantRequest(
    Guid GrantedToAccountId,
    string ScopeCode,
    string Reason,
    DateTimeOffset ExpiresAt);

public sealed record SupportAccessGrantResponse(
    Guid GrantId,
    Guid SupportRequestId,
    Guid GrantedToAccountId,
    string ScopeCode,
    string Reason,
    DateTimeOffset GrantedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt);

public sealed record SupportRequestResponse(
    Guid SupportRequestId,
    Guid TenantId,
    Guid RequesterAccountId,
    string Category,
    string Subject,
    string Description,
    SupportRequestStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt,
    IReadOnlyCollection<SupportAccessGrantResponse> AccessGrants);
