using BizConnect.Auth;
using Microsoft.AspNetCore.Http;

namespace BizConnect.CompanyMembership.API.Security;

// Dedicated private read-only machine trust. Never accepts end-user or header-declared authority.
public static class BillingActivityAuthentication
{
    public const string SchemeName = "BillingActivity";

    private static bool Finance(HttpContext context) => context.Request.Path == "/api/internal/billing/company-search";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "BillingActivityAuthentication";
        options.Audience = "company-membership-service";
        options.Subject = "billing-payment-service";
        options.ScopeSelector = context => Finance(context) ? "payments.finance.read" : "payments.activity.read";
        options.BindingSelector = context => Finance(context)
            ? [new ServiceTokenBinding { SourceClaim = "query_hash", Kind = ServiceTokenBindingKind.QuerySearchHash, FailureMessage = "Invalid query binding." }]
            : [new ServiceTokenBinding { SourceClaim = "resource_id", Kind = ServiceTokenBindingKind.RouteResourceId, FailureMessage = "Invalid resource binding." }];
        options.TrustNotConfiguredMessage = "Billing activity trust is not configured.";
    }
}
