using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BizConnect.IAM.API.Extensions;

/// <summary>Company/Membership: owner lookups bind a tenant; owner access and representative reads bind a company.</summary>
public sealed class CompanyServiceAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration) : MachineAuthentication(options, logger, encoder, configuration)
{
    public const string SchemeName = "CompanyService";
    private bool Lookup => Request.Path == "/api/internal/company/owner-lookup" || Request.Path == "/api/internal/company/association-admins";
    protected override string Section => "CompanyServiceAuthentication";
    protected override string Service => "company-membership-service";
    protected override bool HasScope(string scope) => scope == (Lookup ? "iam.company-owner.lookup" : "iam.company-owner.manage");
    protected override Claim[]? Bind(JsonWebToken token) => IdClaim(token, Lookup ? "tenant_id" : "company_id") is { } claim ? [claim] : null;
}
