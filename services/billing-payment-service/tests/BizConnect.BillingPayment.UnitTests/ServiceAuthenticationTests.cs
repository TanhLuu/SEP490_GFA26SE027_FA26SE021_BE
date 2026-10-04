using System.Security.Cryptography;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Infrastructure.Identity;
using BizConnect.BillingPayment.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class ServiceAuthenticationTests
{
    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task RealRs256Verifier_EnforcesIssuerAudienceSignatureAlgorithmLifetimeAndFailClosedKeyConfiguration()
    {
        using var keys = new ServiceTokens();
        var verifier = new JwtBillingServiceIdentityVerifier(new ConfigurationBuilder().AddInMemoryCollection(keys.Settings).Build());
        var identity = await verifier.VerifyAsync(keys.Token(), default);
        Assert.Equal("company-membership-service", identity!.ServiceName);
        Assert.NotNull(await verifier.VerifyAsync(keys.Token(), default));
        using var wrong = RSA.Create(2048);
        var unsigned = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}") + "." + Base64UrlEncoder.Encode("{\"sub\":\"company-membership-service\"}") + ".";
        foreach (var token in new[] { keys.Token(issuer: "wrong"), keys.Token(audience: "wrong"), keys.Token(keyId: "unknown"), keys.Token(age: -600),
            keys.Token(lifetime: 600), keys.Token(age: 300), keys.Token(signer: wrong), keys.Token(algorithm: SecurityAlgorithms.RsaSha512), unsigned, "not-a-token" })
            Assert.Null(await verifier.VerifyAsync(token, default));
        var rotatedSettings = keys.Settings; rotatedSettings["BillingServiceAuthentication:KeyId"] = "rotated-key";
        rotatedSettings["BillingServiceAuthentication:PublicKeyPem"] = wrong.ExportSubjectPublicKeyInfoPem();
        var rotated = new JwtBillingServiceIdentityVerifier(new ConfigurationBuilder().AddInMemoryCollection(rotatedSettings).Build());
        Assert.Null(await rotated.VerifyAsync(keys.Token(), default));
        Assert.NotNull(await rotated.VerifyAsync(keys.Token(keyId: "rotated-key", signer: wrong), default));
        foreach (var pem in new[] { (string?)null, "invalid-public-key" })
        {
            var settings = keys.Settings; settings["BillingServiceAuthentication:PublicKeyPem"] = pem;
            var closed = new JwtBillingServiceIdentityVerifier(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
            Assert.Equal(503, (await Assert.ThrowsAsync<BillingException>(() => closed.VerifyAsync(keys.Token(), default))).Status);
        }
    }
}
