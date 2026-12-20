using BizConnect.Auth;
using BizConnect.IAM.Application.Common;

namespace BizConnect.IAM.API.Extensions;

/// <summary>B2B Networking: read-only representative lookups, bound to one company.</summary>
public static class B2BLookupAuthentication
{
    public const string SchemeName = "B2BLookup";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "B2BLookupAuthentication";
        options.Audience = "iam-service";
        options.Subject = "b2b-networking-service";
        options.Scope = "b2b.lookup.read";
        options.EmitScopeClaim = false;
        options.BindingFailureMessage = "A signed scope binding is required.";
        options.TrustFailureException = static () => new IamException("SERVICE_TRUST_NOT_CONFIGURED", ErrorKind.Unavailable);
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "company_id",
            OutputClaim = "company_id",
            Kind = ServiceTokenBindingKind.Guid
        });
    }
}
