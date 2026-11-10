using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BizConnect.IAM.API.Extensions;

/// <summary>Platform/Tenant: tenant access, administrator provisioning and support recipients, bound to one tenant.</summary>
public sealed class PlatformServiceAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration) : MachineAuthentication(options, logger, encoder, configuration)
{
    public const string SchemeName = "PlatformService";
    protected override string Section => "PlatformServiceAuthentication";
    protected override string Service => "platform-tenant-service";
    protected override bool HasScope(string scope) => scope.Split(' ').Contains("iam.tenant-access.manage");
    protected override Claim[]? Bind(JsonWebToken token) => IdClaim(token, "tenant_id") is { } claim ? [claim] : null;
}
