using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using BizConnect.IAM.Application.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.IAM.API.Extensions;

/// <summary>Shared machine trust: one short-lived RS256 service JWT per call, audience iam-service.</summary>
/// <remarks>Each scheme pins its own key, issuer, calling service and scope. User JWT/session semantics are separate.</remarks>
public abstract class MachineAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>Configuration section holding Issuer, KeyId and PublicKeyPem.</summary>
    protected abstract string Section { get; }
    protected abstract string Service { get; }
    protected abstract bool HasScope(string scope);
    /// <summary>The signed scope claims the endpoints rely on, or null when the binding is missing.</summary>
    protected abstract Claim[]? Bind(JsonWebToken token);

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var headers = Request.Headers.Authorization;
        if (headers.Count == 0) return AuthenticateResult.NoResult();
        if (headers.Count != 1 || !headers[0]!.StartsWith("Bearer ", StringComparison.Ordinal) || headers[0]!.Length > 8199)
            return AuthenticateResult.Fail("Invalid service authentication.");
        var issuer = configuration[$"{Section}:Issuer"];
        var kid = configuration[$"{Section}:KeyId"];
        var pem = configuration[$"{Section}:PublicKeyPem"];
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
        var result = await new JsonWebTokenHandler { MaximumTokenSizeInBytes = 8192 }.ValidateTokenAsync(headers[0]![7..], new()
        {
            RequireSignedTokens = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } },
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidTypes = ["JWT"], TryAllIssuerSigningKeys = false,
            ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = "iam-service",
            ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(15), IncludeTokenOnFailedValidation = false
        });
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token || token.Kid != kid
            || token.Subject != Service || !token.TryGetPayloadValue<string>("service", out var service) || service != token.Subject
            || token.TryGetPayloadValue<string>("sid", out _) || token.TryGetPayloadValue<string>("sst", out _)
            || !token.TryGetPayloadValue<string>("scope", out var scope) || !HasScope(scope)
            || !token.TryGetPayloadValue<string>("jti", out var tokenId) || !Guid.TryParse(tokenId, out var id) || id == Guid.Empty
            || !token.TryGetPayloadValue<long>("iat", out var issued) || !token.TryGetPayloadValue<long>("nbf", out var begins)
            || !token.TryGetPayloadValue<long>("exp", out var expires) || issued != begins || expires <= issued || expires - issued > 300
            || issued > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 15)
            return AuthenticateResult.Fail("Invalid service authentication.");
        if (Bind(token) is not { } binding) return AuthenticateResult.Fail("A signed scope binding is required.");
        var identity = new ClaimsIdentity([new Claim("sub", service), .. binding], Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }

    /// <summary>A non-empty UUID claim in canonical form, or null.</summary>
    protected static Claim? IdClaim(JsonWebToken token, string name)
        => token.TryGetPayloadValue<string>(name, out var value) && Guid.TryParse(value, out var id) && id != Guid.Empty
            ? new Claim(name, id.ToString("D")) : null;
}
