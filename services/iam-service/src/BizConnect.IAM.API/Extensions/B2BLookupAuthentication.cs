using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BizConnect.IAM.API.Extensions;

/// <summary>B2B Networking: read-only representative lookups, bound to one company.</summary>
public sealed class B2BLookupAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration) : MachineAuthentication(options, logger, encoder, configuration)
{
    public const string SchemeName = "B2BLookup";
    protected override string Section => "B2BLookupAuthentication";
    protected override string Service => "b2b-networking-service";
    protected override bool HasScope(string scope) => scope == "b2b.lookup.read";
    protected override Claim[]? Bind(JsonWebToken token) => IdClaim(token, "company_id") is { } claim ? [claim] : null;
}
