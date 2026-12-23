using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using BizConnect.Auth;
using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Infrastructure.External;
// The deployment supplies private signing material externally. Never serialize configuration or tokens.
public sealed class JwtIamCompanyOwnerCredentials(IConfiguration configuration, TimeProvider clock)
{
    private readonly object gate = new();
    private readonly Dictionary<(Guid Id, string Scope), Entry> cache = new();
    private string? fingerprint;
    private sealed record Entry(string Token, long Issued, long Expires);
    public Task<string> GetAsync(Guid companyId, CancellationToken ct) => TokenAsync(companyId, "iam.company-owner.manage", "company_id", ct);
    public Task<string> GetLookupAsync(Guid tenantId, CancellationToken ct) => TokenAsync(tenantId, "iam.company-owner.lookup", "tenant_id", ct);
    /// <summary>Reads the contact of exactly one account.</summary>
    public Task<string> GetApplicantAsync(Guid accountId, CancellationToken ct) => TokenAsync(accountId, "iam.company-applicant.read", "account_id", ct);
    private Task<string> TokenAsync(Guid companyId, string scope, string binding, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            var issuer = configuration["IamCompanyServiceAuthentication:Issuer"];
            var kid = configuration["IamCompanyServiceAuthentication:KeyId"];
            var pem = configuration["IamCompanyServiceAuthentication:PrivateKeyPem"];
            var ttlText = configuration["IamCompanyServiceAuthentication:TokenLifetimeSeconds"];
            var ttl = ttlText is null ? 120 : int.TryParse(ttlText, out var seconds) ? seconds : 0;
            if (companyId == Guid.Empty || string.IsNullOrWhiteSpace(issuer) || issuer.Length > 500 || string.IsNullOrWhiteSpace(kid) || kid.Length > 128 || string.IsNullOrWhiteSpace(pem) || ttl is < 60 or > 300 || issuer.Any(char.IsControl) || kid.Any(char.IsControl))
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

            var cacheKey = (companyId, scope);
            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            if (cache.TryGetValue(cacheKey, out var old) && now >= old.Issued && now < old.Expires - 15)
                return Task.FromResult(old.Token);
            try
            {
                // Reject public-only material and weak keys before signing.
                var signing = SigningKeys.FromPem(pem, kid);
                var token = new JsonWebTokenHandler
                {
                    SetDefaultTimesOnTokenCreation = false
                }.CreateToken(new SecurityTokenDescriptor { Issuer = issuer, Audience = "iam-service", TokenType = "JWT", Claims = new Dictionary<string, object> { ["sub"] = "company-membership-service", ["service"] = "company-membership-service", ["scope"] = scope, [binding] = companyId.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = now, ["nbf"] = now, ["exp"] = now + ttl }, SigningCredentials = SigningKeys.Credentials(signing) });
                if (cache.Count >= 32)
                    cache.Clear(); // Bounded process-memory cache, not an authentication database.
                cache[cacheKey] = new(token, now, now + ttl);
                return Task.FromResult(token);
            }
            catch (Exception error)when (error is ArgumentException or CryptographicException or SecurityTokenException)
            {
                cache.Clear();
                fingerprint = null;
                throw Missing();
            }
        }
    }

    private static BusinessException Missing() => new(503, "IAM_COMPANY_TRUST_NOT_CONFIGURED");
}
