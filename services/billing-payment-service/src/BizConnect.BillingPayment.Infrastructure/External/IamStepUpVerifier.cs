using System.Security.Cryptography;
using BizConnect.BillingPayment.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.BillingPayment.Infrastructure.External;
/// <summary>
/// Checks IAM's step-up proof (POST /api/accounts/me/step-up) with the IAM public key Billing already trusts for access
/// tokens. The proof has its own audience and type, so an access token can never pass here, nor a proof as an access token.
/// </summary>
public sealed class IamStepUpVerifier(IConfiguration configuration, TimeProvider clock) : IStepUpVerifier
{
    public const string Audience = "bizconnect-step-up";
    public const string TokenType = "step-up+jwt";

    public async Task<bool> VerifyAsync(string? proof, Guid accountId, string purpose, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(proof) || proof.Length > 4096 || accountId == Guid.Empty)
            return false;
        var issuer = configuration["BillingUserAuthentication:Issuer"];
        var kid = configuration["BillingUserAuthentication:KeyId"];
        var pem = configuration["BillingUserAuthentication:PublicKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || pem is null || !pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal))
            throw new BillingException(503, "BILLING_AUTHENTICATION_UNAVAILABLE");
        using var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(pem);
        }
        catch (Exception error) when (error is ArgumentException or CryptographicException)
        {
            throw new BillingException(503, "BILLING_AUTHENTICATION_UNAVAILABLE");
        }
        var result = await new JsonWebTokenHandler { MaximumTokenSizeInBytes = 4096 }.ValidateTokenAsync(proof, new TokenValidationParameters
        {
            RequireSignedTokens = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } },
            ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = Audience, ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30), ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidTypes = [TokenType],
            TryAllIssuerSigningKeys = false, IncludeTokenOnFailedValidation = false, LogTokenId = false,
            LifetimeValidator = (begins, expires, _, _) => begins is { } from && expires is { } until && until - from <= TimeSpan.FromMinutes(5)
                && from <= clock.GetUtcNow().UtcDateTime.AddSeconds(30) && until > clock.GetUtcNow().UtcDateTime.AddSeconds(-30)
        });
        return result.IsValid && result.SecurityToken is JsonWebToken token && token.Kid == kid
            && token.Subject == accountId.ToString("D") && token.TryGetPayloadValue<string>("purpose", out var claimed) && claimed == purpose;
    }
}
