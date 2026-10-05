namespace BizConnect.PlatformTenant.API.Authentication;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = string.Empty;

    public string Audience { get; init; } = string.Empty;

    public string SigningKey { get; init; } = string.Empty;

    public string SigningAlgorithm { get; init; } = "HS256";

    public string AccountIdClaim { get; init; } = "sub";

    public string RoleClaim { get; init; } = "role";

    public string PermissionClaim { get; init; } = "permission";

    public string TenantIdClaim { get; init; } = "tenant_id";

    public string SuperAdminRole { get; init; } = "SUPER_ADMIN";
}
