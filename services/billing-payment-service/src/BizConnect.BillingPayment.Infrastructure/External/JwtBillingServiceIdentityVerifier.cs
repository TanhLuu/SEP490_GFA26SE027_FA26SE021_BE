using BizConnect.BillingPayment.Application.Common;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.BillingPayment.Infrastructure.External;
// Only verification material belongs in Billing. The caller's signing key never enters this service.
public sealed class JwtBillingServiceIdentityVerifier(IConfiguration configuration) : IBillingServiceIdentityVerifier
{
    public async Task<BillingServiceIdentity?> VerifyAsync(string bearer, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(configuration["BillingServiceAuthentication:Issuer"]) && string.IsNullOrWhiteSpace(configuration["BillingPlatformServiceAuthentication:Issuer"]))
            throw new BillingException(503, "TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED");
        if (bearer.Length > 8192)
            return null;
        string subject;
        try
        {
            subject = new JsonWebToken(bearer).Subject;
        }
        catch (ArgumentException)
        {
            return null;
        }

        var prefix = subject switch
        {
            "platform-tenant-service" => "BillingPlatformServiceAuthentication",
            "community-event-service" => "BillingCommunityServiceAuthentication",
            _ => "BillingServiceAuthentication"
        };
        var issuer = configuration[$"{prefix}:Issuer"];
        var pem = configuration[$"{prefix}:PublicKeyPem"];
        var kid = configuration[$"{prefix}:KeyId"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(pem) || string.IsNullOrWhiteSpace(kid))
            throw new BillingException(503, "TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED");
        using var rsa = RSA.Create();
        try
        {
            // Only SubjectPublicKeyInfo PUBLIC KEY is accepted; reject private-key PEM configuration.
            if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal))
                throw new CryptographicException();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048)
                throw new CryptographicException();
        }
        catch (Exception e)when (e is ArgumentException or CryptographicException)
        {
            throw new BillingException(503, "TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED");
        }

        var parameters = new TokenValidationParameters
        {
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(rsa)
            {
                KeyId = kid,
                CryptoProviderFactory = new CryptoProviderFactory
                {
                    CacheSignatureProviders = false
                }
            },
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = "billing-payment-service",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(15),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidTypes = ["JWT"],
            TryAllIssuerSigningKeys = false,
            IncludeTokenOnFailedValidation = false,
            LogTokenId = false
        };
        var result = await new JsonWebTokenHandler
        {
            MaximumTokenSizeInBytes = 8192
        }.ValidateTokenAsync(bearer, parameters);
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token || token.Kid != kid)
            return null;
        if (!token.TryGetPayloadValue<long>("iat", out var issued) || !token.TryGetPayloadValue<long>("exp", out var expires) || !token.TryGetPayloadValue<long>("nbf", out var begins) || expires <= issued || expires - issued > 300 || begins != issued || issued > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 15 || !token.TryGetPayloadValue<string>("sub", out var service) || !token.TryGetPayloadValue<string>("service", out var explicitService) || service != explicitService || string.IsNullOrWhiteSpace(service) || service.Length > 100 || service != subject || token.TryGetPayloadValue<string>("sid", out _) || token.TryGetPayloadValue<string>("sst", out _) || !token.TryGetPayloadValue<string>("jti", out var tokenId) || !Guid.TryParse(tokenId, out var jti) || jti == Guid.Empty || !token.TryGetPayloadValue<string>("scope", out var scope) || scope.Length > 500)
            return null;
        Guid? tenant = null;
        if (token.TryGetPayloadValue<string>("tenant_id", out var tenantText))
        {
            if (!Guid.TryParse(tenantText, out var id) || id == Guid.Empty)
                return null;
            tenant = id;
        }

        return new(service, tenant, scope.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
