using BizConnect.Auth;
using BizConnect.IAM.Application.Common;

namespace BizConnect.IAM.API.Extensions;

/// <summary>Platform/Tenant: tenant access and administrator provisioning, bound to one tenant.</summary>
public static class PlatformServiceAuthentication
{
    public const string SchemeName = "PlatformService";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "PlatformServiceAuthentication";
        options.Audience = "iam-service";
        options.Subject = "platform-tenant-service";
        options.Scope = "iam.tenant-access.manage";
        options.ScopeIsSpaceSeparatedList = true;
        options.EmitScopeClaim = false;
        options.BindingFailureMessage = "A signed scope binding is required.";
        options.TrustFailureException = static () => new IamException("SERVICE_TRUST_NOT_CONFIGURED", ErrorKind.Unavailable);
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "tenant_id",
            OutputClaim = "tenant_id",
            Kind = ServiceTokenBindingKind.Guid
        });
    }
}

/// <summary>Platform/Tenant: the read-only support recipient lookup, bound to the association or company asked about. Its
/// own scope, so the token that only reads recipients cannot change tenant access, and the reverse.</summary>
public static class PlatformSupportRecipientsAuthentication
{
    public const string SchemeName = "PlatformSupportRecipients";

    public static void Configure(ServiceTokenAuthenticationOptions options)
    {
        options.Section = "PlatformServiceAuthentication";
        options.Audience = "iam-service";
        options.Subject = "platform-tenant-service";
        options.Scope = "iam.support-recipients.read";
        options.ScopeIsSpaceSeparatedList = true;
        options.EmitScopeClaim = false;
        options.BindingFailureMessage = "A signed scope binding is required.";
        options.TrustFailureException = static () => new IamException("SERVICE_TRUST_NOT_CONFIGURED", ErrorKind.Unavailable);
        options.Bindings.Add(new ServiceTokenBinding
        {
            SourceClaim = "tenant_id",
            OutputClaim = "tenant_id",
            Kind = ServiceTokenBindingKind.Guid
        });
    }
}
