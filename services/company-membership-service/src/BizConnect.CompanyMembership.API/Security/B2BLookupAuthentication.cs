using BizConnect.Auth;

namespace BizConnect.CompanyMembership.API.Security;

// Dedicated private read-only machine trust. Never accepts end-user or header-declared authority.
public static class B2BLookupAuthentication
{
    public const string SchemeName = "B2BLookup";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "B2BLookupAuthentication";
        options.Audience = "company-membership-service";
        options.Subject = "b2b-networking-service";
        options.Scope = "b2b.lookup.read";
        options.TrustNotConfiguredMessage = "B2B read trust is not configured.";
    }
}
