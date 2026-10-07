namespace BizConnect.CommunityEvent.API.Integration;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = string.Empty;

    public string Audience { get; init; } = string.Empty;

    public string KeyId { get; init; } = string.Empty;
    public string PublicKeyPem { get; init; } = string.Empty;
    public string IamBaseUrl { get; init; } = string.Empty;

    public string AccountIdClaim { get; } = "sub";

    public string RoleClaim { get; } = "role";

    public string PermissionClaim { get; } = "permission";

    public string TenantIdClaim { get; } = "tenant_id";

    public string SuperAdminRole { get; } = "SUPER_ADMIN";
}
