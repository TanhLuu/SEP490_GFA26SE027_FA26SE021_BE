using System.Security.Claims;
using System.Text.Encodings.Web;
using BizConnect.IAM.API.Extensions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BizConnect.IAM.API.Security;

/// <summary>Insights/Audit: private read-only evidence, bound to one tenant or the whole platform.</summary>
public sealed class InsightsReadAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration) : MachineAuthentication(options, logger, encoder, configuration)
{
    public const string SchemeName = "InsightsRead";
    protected override string Section => "InsightsReadAuthentication";
    protected override string Service => "insights-audit-service";
    protected override bool HasScope(string scope) => scope == "insights.read";
    protected override Claim[]? Bind(JsonWebToken token)
        => token.TryGetPayloadValue<string>("tenant", out var tenant) && (tenant == "PLATFORM" || Guid.TryParse(tenant, out var id) && id != Guid.Empty)
            ? [new Claim("scope", "insights.read"), new Claim("insights.read.tenant", tenant)] : null;
}
