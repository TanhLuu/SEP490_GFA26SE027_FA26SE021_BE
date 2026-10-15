using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CompanyMembership.API.Security;

// Dedicated tenant/company-bound machine trust. Never accepts end-user or header-declared authority.
public sealed class MembershipBenefitAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration config) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "MembershipBenefits";
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var headers = Request.Headers.Authorization;
        if (headers.Count == 0) return AuthenticateResult.NoResult();
        if (headers.Count != 1 || !headers[0]!.StartsWith("Bearer ", StringComparison.Ordinal) || headers[0]!.Length > 8199)
            return AuthenticateResult.Fail("Invalid service authentication.");
        var issuer = config["MembershipBenefitAuthentication:Issuer"];
        var kid = config["MembershipBenefitAuthentication:KeyId"];
        var pem = config["MembershipBenefitAuthentication:PublicKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem))
            return AuthenticateResult.Fail("Membership benefit trust is not configured.");
        using var rsa = RSA.Create();
        try
        {
            if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal)) throw new CryptographicException();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw new CryptographicException();
        }
        catch (Exception e) when (e is ArgumentException or CryptographicException)
        { return AuthenticateResult.Fail("Invalid service trust."); }
        var result = await new JsonWebTokenHandler { MaximumTokenSizeInBytes = 8192 }.ValidateTokenAsync(headers[0]![7..], new()
        {
            RequireSignedTokens = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } },
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidTypes = ["JWT"], TryAllIssuerSigningKeys = false,
            ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = "company-membership-service",
            ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(15), IncludeTokenOnFailedValidation = false
        });
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token || token.Kid != kid
            || token.Subject != "b2b-networking-service" || !token.TryGetPayloadValue<string>("service", out var service) || service != token.Subject
            || !token.TryGetPayloadValue<string>("scope", out var scope) || scope != "membership.benefits.write"
            || token.TryGetPayloadValue<string>("sid", out _) || token.TryGetPayloadValue<string>("sst", out _)
            || !token.TryGetPayloadValue<string>("jti", out var jti) || !Guid.TryParse(jti, out var id) || id == Guid.Empty

            || !token.TryGetPayloadValue<long>("iat", out var issued) || !token.TryGetPayloadValue<long>("nbf", out var begins)
            || !token.TryGetPayloadValue<long>("exp", out var expires) || issued != begins || expires <= issued || expires - issued > 300
            || issued > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 15) return AuthenticateResult.Fail("Invalid service authentication.");
        if (!token.TryGetPayloadValue<string>("tenant_id", out var tenant) || !Guid.TryParse(tenant, out var tenantId) || tenantId == Guid.Empty
            || !token.TryGetPayloadValue<string>("company_id", out var company) || !Guid.TryParse(company, out var companyId) || companyId == Guid.Empty)
            return AuthenticateResult.Fail("Invalid service scope.");
        return AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(
            [new("sub", service), new("scope", "membership.benefits.write"), new("tenant_id", tenantId.ToString("D")), new("company_id", companyId.ToString("D"))], SchemeName)), SchemeName));
    }
}
