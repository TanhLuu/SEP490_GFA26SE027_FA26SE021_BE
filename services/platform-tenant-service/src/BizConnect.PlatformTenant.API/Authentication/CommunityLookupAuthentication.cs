using BizConnect.Auth;

namespace BizConnect.PlatformTenant.API.Authentication;

// Dedicated private read-only machine trust. Never accepts end-user or header-declared authority.
public static class CommunityLookupAuthentication
{
    public const string SchemeName = "CommunityLookup";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "CommunityLookupAuthentication";
        options.Audience = "platform-tenant-service";
        options.Subject = "community-event-service";
        options.Scope = "community.lookup.read";
        options.EmitScopeClaim = false;
        options.TrustNotConfiguredMessage = "Community read trust is not configured.";
        options.BindingFailureMessage = "Invalid service authentication.";
        options.InvalidTokenLogTemplate = "Community service token rejected: {ErrorType}";
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "tenant_id",
            OutputClaim = "tenant_id",
            Kind = ServiceTokenBindingKind.Guid
        });
    }
}
