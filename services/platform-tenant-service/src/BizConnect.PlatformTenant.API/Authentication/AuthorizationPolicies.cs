using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

namespace BizConnect.PlatformTenant.API.Authentication;
public static class AuthorizationPolicies
{
    public const string Authenticated = "Authenticated";
    public const string SuperAdminOnly = "SuperAdminOnly";
    public const string TenantScopedOperator = "TenantScopedOperator";
}
