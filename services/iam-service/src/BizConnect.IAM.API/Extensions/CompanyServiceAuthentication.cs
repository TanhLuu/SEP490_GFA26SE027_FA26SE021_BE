using BizConnect.Auth;
using BizConnect.IAM.Application.Common;
using Microsoft.AspNetCore.Http;

namespace BizConnect.IAM.API.Extensions;

/// <summary>Company/Membership: owner lookups bind a tenant; owner access and representative reads bind a company.</summary>
public static class CompanyServiceAuthentication
{
    public const string SchemeName = "CompanyService";

    private static bool Lookup(HttpContext context)
        => context.Request.Path == "/api/internal/company/owner-lookup" || context.Request.Path == "/api/internal/company/association-admins";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "CompanyServiceAuthentication";
        options.Audience = "iam-service";
        options.Subject = "company-membership-service";
        options.ScopeSelector = context => Lookup(context) ? "iam.company-owner.lookup" : "iam.company-owner.manage";
        options.BindingSelector = context => Lookup(context)
            ? [new ServiceTokenBinding { SourceClaim = "tenant_id", OutputClaim = "tenant_id", Kind = ServiceTokenBindingKind.Guid }]
            : [new ServiceTokenBinding { SourceClaim = "company_id", OutputClaim = "company_id", Kind = ServiceTokenBindingKind.Guid }];
        options.EmitScopeClaim = false;
        options.BindingFailureMessage = "A signed scope binding is required.";
        options.TrustFailureException = static () => new IamException("SERVICE_TRUST_NOT_CONFIGURED", ErrorKind.Unavailable);
    }
}
