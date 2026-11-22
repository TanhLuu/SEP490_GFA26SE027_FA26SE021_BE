using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Infrastructure.External;
// The deployment supplies private signing material externally. Never serialize configuration or tokens.
public sealed class JwtBillingCallCredentials(IConfiguration configuration, TimeProvider clock) : IBillingCallCredentials
{
    private readonly object gate = new();
    private readonly Dictionary<(BillingCredentialPurpose, Guid), Entry> cache = new();
    private string? fingerprint;
    private sealed record Entry(string Token, long Issued, long Expires);
    public static string Scope(BillingCredentialPurpose purpose) => purpose switch
    {
        BillingCredentialPurpose.ServiceInvoiceCreate => "billing.membership-fee.create",
        BillingCredentialPurpose.ServiceInvoiceRead => "billing.membership-fee.read",
        BillingCredentialPurpose.ServiceInvoiceCancel => "billing.membership-fee.read billing.membership-fee.cancel",
        _ => throw new BusinessException(503, "BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED")};
    public Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose, Guid tenantId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            var issuer = configuration["BillingServiceAuthentication:Issuer"];
            var kid = configuration["BillingServiceAuthentication:KeyId"];
            var pem = configuration["BillingServiceAuthentication:PrivateKeyPem"];
            var ttlText = configuration["BillingServiceAuthentication:TokenLifetimeSeconds"];
            var ttl = ttlText is null ? 120 : int.TryParse(ttlText, out var seconds) ? seconds : 0;
            if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(issuer) || issuer.Length > 500 || string.IsNullOrWhiteSpace(kid) || kid.Length > 128 || string.IsNullOrWhiteSpace(pem) || ttl is < 60 or > 300 || issuer.Any(char.IsControl) || kid.Any(char.IsControl))
            {
                cache.Clear();
                fingerprint = null;
                throw Missing();
            }

            var current = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{issuer}\0{kid}\0{ttl}\0{pem}")));
            if (fingerprint != current)
            {
                cache.Clear();
                fingerprint = current;
            }

            var scope = Scope(purpose);
            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            if (cache.TryGetValue((purpose, tenantId), out var old) && now >= old.Issued && now < old.Expires - 15)
                return Task.FromResult(new BillingCallCredential("Bearer", old.Token));
            using var rsa = RSA.Create();
            try
            {
                // Reject public-only material and weak keys before signing; RSA is disposed after this operation.
                if (!pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal) && !pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal))
                    throw new CryptographicException();
                rsa.ImportFromPem(pem);
                if (rsa.KeySize < 2048)
                    throw new CryptographicException();
                var token = new JsonWebTokenHandler
                {
                    SetDefaultTimesOnTokenCreation = false
                }.CreateToken(new SecurityTokenDescriptor { Issuer = issuer, Audience = "billing-payment-service", TokenType = "JWT", Claims = new Dictionary<string, object> { ["sub"] = "company-membership-service", ["service"] = "company-membership-service", ["scope"] = scope, ["tenant_id"] = tenantId.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = now, ["nbf"] = now, ["exp"] = now + ttl }, SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256) });
                if (cache.Count >= 32)
                    cache.Clear(); // Bounded process-memory cache, not an authentication database.
                cache[(purpose, tenantId)] = new(token, now, now + ttl);
                return Task.FromResult(new BillingCallCredential("Bearer", token));
            }
            catch (Exception error)when (error is ArgumentException or CryptographicException or SecurityTokenException)
            {
                cache.Clear();
                fingerprint = null;
                throw Missing();
            }
        }
    }

    private static BusinessException Missing() => new(503, "BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED");
}
