using BizConnect.Auth;
using BizConnect.IAM.Application.Common;

namespace BizConnect.IAM.API.Security;

/// <summary>Insights/Audit: private read-only evidence, bound to one tenant or the whole platform.</summary>
public static class InsightsReadAuthentication
{
    public const string SchemeName = "InsightsRead";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "InsightsReadAuthentication";
        options.Audience = "iam-service";
        options.Subject = "insights-audit-service";
        options.Scope = "insights.read";
        options.BindingFailureMessage = "A signed scope binding is required.";
        options.TrustFailureException = static () => new IamException("SERVICE_TRUST_NOT_CONFIGURED", ErrorKind.Unavailable);
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "tenant",
            OutputClaim = "insights.read.tenant",
            Kind = ServiceTokenBindingKind.TenantOrPlatform
        });
    }
}
