using BizConnect.Auth;

namespace BizConnect.BillingPayment.API.Security;

// Dedicated private read-only machine trust. Never accepts end-user or header-declared authority.
public static class InsightsReadAuthentication
{
    public const string SchemeName = "InsightsRead";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "InsightsReadAuthentication";
        options.Audience = "billing-payment-service";
        options.Subject = "insights-audit-service";
        options.Scope = "insights.read";
        options.TrustNotConfiguredMessage = "Insights read trust is not configured.";
        options.BindingFailureMessage = "Invalid scope binding.";
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "tenant",
            OutputClaim = "insights.read.tenant",
            Kind = ServiceTokenBindingKind.TenantOrPlatform
        });
    }
}
