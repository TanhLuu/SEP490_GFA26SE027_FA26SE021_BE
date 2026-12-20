using BizConnect.Auth;

namespace BizConnect.PlatformTenant.API.Authentication;

// Dedicated private read-only machine trust. Never accepts end-user or header-declared authority.
public static class B2BLookupAuthentication
{
    public const string SchemeName = "B2BLookup";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "B2BLookupAuthentication";
        options.Audience = "platform-tenant-service";
        options.Subject = "b2b-networking-service";
        options.Scope = "b2b.lookup.read";
        options.EmitScopeClaim = false;
        options.TrustNotConfiguredMessage = "B2B read trust is not configured.";
        options.BindingFailureMessage = "Invalid service authentication.";
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "tenant_id",
            OutputClaim = "tenant_id",
            Kind = ServiceTokenBindingKind.Guid
        });
    }
}
