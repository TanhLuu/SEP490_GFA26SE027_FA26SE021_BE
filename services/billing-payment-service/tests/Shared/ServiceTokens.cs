using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.BillingPayment.Testing;

public sealed class ServiceTokens : IDisposable
{
    private readonly RSA key = RSA.Create(2048);
    public const string Issuer = "urn:bizconnect:controlled-services";
    public Dictionary<string, string?> Settings => new()
    {
        ["BillingServiceAuthentication:Issuer"] = Issuer,
        ["BillingServiceAuthentication:KeyId"] = "controlled-key",
        ["BillingServiceAuthentication:PublicKeyPem"] = key.ExportSubjectPublicKeyInfoPem()
    };
    public string Token(string service = "company-membership-service", string scope = "billing.membership-fee.create billing.membership-fee.read",
        string? issuer = null, string? audience = null, int age = 0, int lifetime = 120, Guid? tenant = null, RSA? signer = null, string algorithm = SecurityAlgorithms.RsaSha256, string keyId = "controlled-key")
    {
        var now = DateTimeOffset.UtcNow.AddSeconds(age).ToUnixTimeSeconds();
        var claims = new Dictionary<string, object> { ["sub"] = service, ["service"] = service, ["jti"] = Guid.NewGuid().ToString(),
            ["scope"] = scope, ["iat"] = now, ["nbf"] = now, ["exp"] = now + lifetime };
        if (tenant is not null) claims["tenant_id"] = tenant.ToString()!;
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer ?? Issuer, Audience = audience ?? "billing-payment-service", Claims = claims, TokenType = "JWT",
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(signer ?? key) { KeyId = keyId }, algorithm)
        });
    }
    public void Dispose() => key.Dispose();
}
