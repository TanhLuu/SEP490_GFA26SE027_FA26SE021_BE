using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using BizConnect.IAM.Application.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.IAM.API.Extensions;

// Independent machine trust; user JWT/session semantics remain unchanged.
public sealed class CompanyServiceAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "CompanyService";
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return AuthenticateResult.NoResult();
        var issuer = configuration["CompanyServiceAuthentication:Issuer"];
        var kid = configuration["CompanyServiceAuthentication:KeyId"];
        var pem = configuration["CompanyServiceAuthentication:PublicKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem))
            throw new IamException("SERVICE_TRUST_NOT_CONFIGURED", ErrorKind.Unavailable);
        using var rsa = RSA.Create();
        try
        {
            if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal)) throw new CryptographicException();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw new CryptographicException();
        }
        catch (Exception error) when (error is CryptographicException or ArgumentException)
        { throw new IamException("SERVICE_TRUST_NOT_CONFIGURED", ErrorKind.Unavailable); }
        var result = await new JsonWebTokenHandler { MaximumTokenSizeInBytes = 8192 }.ValidateTokenAsync(header[7..], new()
        {
            RequireSignedTokens = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } },
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidTypes = ["JWT"], TryAllIssuerSigningKeys = false,
            ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = "iam-service",
            ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(15), IncludeTokenOnFailedValidation = false
        });
        var lookup = Request.Path == "/api/internal/company/owner-lookup" || Request.Path == "/api/internal/company/association-admins";
        var requiredScope = lookup ? "iam.company-owner.lookup" : "iam.company-owner.manage";
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token || token.Kid != kid
            || token.Subject != "company-membership-service" || !token.TryGetPayloadValue<string>("service", out var service) || service != token.Subject
            || token.TryGetPayloadValue<string>("sid", out _) || token.TryGetPayloadValue<string>("sst", out _)
            || !token.TryGetPayloadValue<string>("scope", out var scopes) || scopes != requiredScope
            || !token.TryGetPayloadValue<string>("jti", out var tokenId) || !Guid.TryParse(tokenId, out var id) || id == Guid.Empty
            || !token.TryGetPayloadValue<long>("iat", out var issued) || !token.TryGetPayloadValue<long>("nbf", out var begins)
            || !token.TryGetPayloadValue<long>("exp", out var expires) || issued != begins || expires <= issued || expires - issued > 300
            || issued > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 15)
            return AuthenticateResult.Fail("Invalid service authentication.");
        var scopeClaim = lookup ? "tenant_id" : "company_id";
        if (!token.TryGetPayloadValue<string>(scopeClaim, out var company) || !Guid.TryParse(company, out var companyId) || companyId == Guid.Empty)
            return AuthenticateResult.Fail("A signed company scope is required.");
        var identity = new ClaimsIdentity([new Claim("sub", service), new Claim(scopeClaim, companyId.ToString())], SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}
