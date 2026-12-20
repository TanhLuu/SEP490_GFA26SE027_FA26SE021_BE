using BizConnect.Auth;

namespace BizConnect.CompanyMembership.API.Security;

// Dedicated private read-only machine trust. Never accepts end-user or header-declared authority.
public static class BillingActivityAuthentication
{
    public const string SchemeName = "BillingActivity";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "BillingActivityAuthentication";
        options.Audience = "company-membership-service";
        options.Subject = "billing-payment-service";
        options.Scope = "payments.activity.read";
        options.TrustNotConfiguredMessage = "Billing activity trust is not configured.";
        options.BindingFailureMessage = "Invalid resource binding.";
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "resource_id",
            Kind = ServiceTokenBindingKind.RouteResourceId
        });
    }
}
