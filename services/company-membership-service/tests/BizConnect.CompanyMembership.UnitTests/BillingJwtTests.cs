using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class BillingJwtTests
{
    private sealed class Clock : TimeProvider { public DateTimeOffset Now = DateTimeOffset.UtcNow; public override DateTimeOffset GetUtcNow() => Now; }
    private static IConfigurationRoot Config(RSA key) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    { ["BillingServiceAuthentication:Issuer"] = "controlled-company-issuer", ["BillingServiceAuthentication:KeyId"] = "ephemeral-key",
        ["BillingServiceAuthentication:PrivateKeyPem"] = key.ExportPkcs8PrivateKeyPem() }).Build();
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ProductionSigner_ExactBillingClaimsScopesAndSignature_CacheRefreshAndRotation()
    {
        using var key = RSA.Create(2048); using var rotated = RSA.Create(2048);
        var config = Config(key); var clock = new Clock(); var signer = new JwtBillingCallCredentials(config, clock); var tenant = Guid.NewGuid();
        foreach (var purpose in Enum.GetValues<BillingCredentialPurpose>())
        {
            var credential = await signer.GetAsync(purpose, tenant, default);
            var token = new JsonWebToken(credential.Value);
            Assert.Equal("RS256", token.Alg); Assert.Equal("JWT", token.Typ); Assert.Equal("ephemeral-key", token.Kid);
            Assert.Equal("controlled-company-issuer", token.Issuer); Assert.Equal("billing-payment-service", Assert.Single(token.Audiences));
            Assert.Equal("company-membership-service", token.Subject); Assert.Equal(token.Subject, token.GetClaim("service").Value);
            Assert.Equal(JwtBillingCallCredentials.Scope(purpose), token.GetClaim("scope").Value);
            Assert.Equal(tenant.ToString("D"), token.GetClaim("tenant_id").Value); Assert.True(Guid.TryParse(token.Id, out _));
            Assert.Equal(token.IssuedAt, token.ValidFrom); Assert.Equal(TimeSpan.FromSeconds(120), token.ValidTo - token.IssuedAt);
            var validation = await new JsonWebTokenHandler().ValidateTokenAsync(credential.Value, new TokenValidationParameters
            { ValidIssuer = token.Issuer, ValidAudience = "billing-payment-service", IssuerSigningKey = new RsaSecurityKey(key) { KeyId = token.Kid },
                ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 }, ClockSkew = TimeSpan.FromSeconds(15) });
            Assert.True(validation.IsValid);
            Assert.Equal(credential.Value, (await signer.GetAsync(purpose, tenant, default)).Value);
            Assert.DoesNotContain(credential.Value, credential.ToString());
        }
        var first = await signer.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, tenant, default);
        var concurrent = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => Task.Run(() => signer.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, tenant, default))));
        Assert.All(concurrent, x => Assert.Equal(first.Value, x.Value));
        clock.Now = clock.Now.AddSeconds(106);
        Assert.NotEqual(first.Value, (await signer.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, tenant, default)).Value);
        config["BillingServiceAuthentication:KeyId"] = "rotated-key"; config["BillingServiceAuthentication:PrivateKeyPem"] = rotated.ExportPkcs8PrivateKeyPem();
        var next = await signer.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, tenant, default);
        Assert.Equal("rotated-key", new JsonWebToken(next.Value).Kid);
        Assert.NotEqual(first.Value, next.Value);
        // Cache remains bounded while issuing distinct tenant-scoped credentials.
        foreach (var id in Enumerable.Range(0, 40).Select(_ => Guid.NewGuid())) await signer.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, id, default);
        var field = typeof(JwtBillingCallCredentials).GetField("cache", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Assert.InRange(((System.Collections.IDictionary)field.GetValue(signer)!).Count, 1, 32);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task MissingInvalidOrRotatedAwaySigningConfig_FailsClosedAndDoesNotReuseCache()
    {
        using var key = RSA.Create(2048); using var weak = RSA.Create(1024); var config = Config(key);
        var signer = new JwtBillingCallCredentials(config, new Clock()); var tenant = Guid.NewGuid();
        await signer.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, tenant, default);
        foreach (var value in new string?[] { null, "invalid", key.ExportSubjectPublicKeyInfoPem(), weak.ExportPkcs8PrivateKeyPem() })
        {
            config["BillingServiceAuthentication:PrivateKeyPem"] = value;
            var error = await Assert.ThrowsAsync<BusinessException>(() => signer.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, tenant, default));
            Assert.Equal(503, error.Status); Assert.Equal("BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED", error.Code);
            Assert.DoesNotContain("BEGIN", error.Message);
        }
        config["BillingServiceAuthentication:PrivateKeyPem"] = key.ExportPkcs8PrivateKeyPem();
        foreach (var value in new[] { "0", "301", "invalid" })
        { config["BillingServiceAuthentication:TokenLifetimeSeconds"] = value; await Assert.ThrowsAsync<BusinessException>(() => signer.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, tenant, default)); }
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => signer.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, tenant, cancel.Token));
    }
}
