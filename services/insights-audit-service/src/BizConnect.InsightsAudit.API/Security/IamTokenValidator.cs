using System.Security.Cryptography;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.InsightsAudit.API.Security;

// IAM grants no role/scope in its access JWT. This local check is followed by uncached
// IAM account/session and context checks; signature validity never grants business authority.
public sealed class IamTokenValidator(IConfiguration configuration)
{
    public async Task<Guid> AccountAsync(string bearer, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var issuer = configuration["InsightsUserAuthentication:Issuer"];
        var audience = configuration["InsightsUserAuthentication:Audience"];
        var kid = configuration["InsightsUserAuthentication:KeyId"];
        var pem = configuration["InsightsUserAuthentication:PublicKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) ||
            string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem)) throw Unconfigured();
        using var rsa = RSA.Create();
        try
        {
            if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal)) throw new CryptographicException();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw new CryptographicException();
        }
        catch (Exception error) when (error is ArgumentException or CryptographicException) { throw Unconfigured(); }
        var result = await new JsonWebTokenHandler { MaximumTokenSizeInBytes = 8192 }.ValidateTokenAsync(bearer, new TokenValidationParameters
        {
            RequireSignedTokens = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } },
            ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = audience,
            ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30), ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidTypes = ["JWT"], TryAllIssuerSigningKeys = false, IncludeTokenOnFailedValidation = false, LogTokenId = false
        });
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token || token.Kid != kid ||
            !Id(token, "sub", out var account) || !Id(token, "sid", out _) || !Id(token, "sst", out _) || !Id(token, "jti", out _) ||
            !token.TryGetPayloadValue<long>("iat", out var issued) || !token.TryGetPayloadValue<long>("nbf", out var begins) ||
            !token.TryGetPayloadValue<long>("exp", out var expires) || begins != issued || expires <= issued || expires - issued > 3600 ||
            issued > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 30)
            throw new InsightsFailure(InsightsFailureKind.Unauthenticated, "UNAUTHORIZED");
        return account;
    }
    private static bool Id(JsonWebToken token, string name, out Guid id)
    { id = Guid.Empty; return token.TryGetPayloadValue<string>(name, out var text) && Guid.TryParse(text, out id) && id != Guid.Empty; }
    private static InsightsFailure Unconfigured() => new(InsightsFailureKind.Unavailable, "TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED");
}
