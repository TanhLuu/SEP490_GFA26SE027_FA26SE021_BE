using BizConnect.Auth;

namespace BizConnect.CompanyMembership.API.Security;

// Dedicated tenant/company-bound machine trust. Never accepts end-user or header-declared authority.
public static class MembershipBenefitAuthentication
{
    public const string SchemeName = "MembershipBenefits";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "MembershipBenefitAuthentication";
        options.Audience = "company-membership-service";
        options.Subject = "b2b-networking-service";
        options.Scope = "membership.benefits.write";
        options.TrustNotConfiguredMessage = "Membership benefit trust is not configured.";
        options.BindingFailureMessage = "Invalid service scope.";
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "tenant_id",
            OutputClaim = "tenant_id",
            Kind = ServiceTokenBindingKind.Guid
        });
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "company_id",
            OutputClaim = "company_id",
            Kind = ServiceTokenBindingKind.Guid
        });
    }
}
