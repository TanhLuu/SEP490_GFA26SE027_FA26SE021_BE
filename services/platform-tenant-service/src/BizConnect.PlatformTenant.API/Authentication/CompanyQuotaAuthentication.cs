using BizConnect.Auth;

namespace BizConnect.PlatformTenant.API.Authentication;

// Dedicated private read-only machine trust. Never accepts end-user or header-declared authority.
public static class CompanyQuotaAuthentication
{
    public const string SchemeName = "CompanyQuota";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "CompanyQuotaAuthentication";
        options.Audience = "platform-tenant-service";
        options.Subject = "company-membership-service";
        options.Scope = "platform.quota.read";
        options.EmitScopeClaim = false;
        options.TrustNotConfiguredMessage = "Company quota trust is not configured.";
        options.BindingFailureMessage = "Invalid service authentication.";
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "tenant_id",
            OutputClaim = "tenant_id",
            Kind = ServiceTokenBindingKind.Guid
        });
    }
}
