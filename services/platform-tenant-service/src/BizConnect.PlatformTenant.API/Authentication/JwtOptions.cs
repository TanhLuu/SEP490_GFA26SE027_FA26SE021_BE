using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

namespace BizConnect.PlatformTenant.API.Authentication;
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public string KeyId { get; init; } = string.Empty;
    public string PublicKeyPem { get; init; } = string.Empty;
    public bool UseJwks { get; init; }
    public string IamBaseUrl { get; init; } = string.Empty;
    public string AccountIdClaim { get; } = "sub";
    public string RoleClaim { get; } = "platform:verified_role";
    public string PermissionClaim { get; } = "platform:verified_permission";
    public string TenantIdClaim { get; } = "platform:verified_tenant";
    public string CompanyIdClaim { get; } = "platform:verified_company";
    public string SuperAdminRole { get; } = "SUPER_ADMIN";
}
