using BizConnect.Auth;

namespace BizConnect.PlatformTenant.API.Authentication;

// Dedicated private read-only machine trust. Never accepts end-user or header-declared authority.
public static class IamTenantActivityAuthentication
{
    public const string SchemeName = "IamTenantActivity";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "IamTenantActivityAuthentication";
        options.Audience = "platform-tenant-service";
        options.Subject = "iam-service";
        options.Scope = "tenant.activity.read";
        options.TrustNotConfiguredMessage = "IAM tenant activity trust is not configured.";
        options.BindingFailureMessage = "Invalid resource binding.";
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "resource_id",
            Kind = ServiceTokenBindingKind.RouteResourceId
        });
    }
}
