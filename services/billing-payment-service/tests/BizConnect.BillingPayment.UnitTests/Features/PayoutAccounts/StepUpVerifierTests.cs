using System.Security.Cryptography;
using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts;

// Regression tests (not Report 5 cases): Billing accepts only IAM's fresh step-up proof.
public sealed class StepUpVerifierTests
{
    private static readonly RSA Iam = RSA.Create(2048);
    private readonly Guid _account = Guid.NewGuid();

    private static IamStepUpVerifier Verifier() => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["BillingUserAuthentication:Issuer"] = "iam",
        ["BillingUserAuthentication:KeyId"] = "k1",
        ["BillingUserAuthentication:PublicKeyPem"] = Iam.ExportSubjectPublicKeyInfoPem()
    }).Build(), TimeProvider.System);

    /// <summary>A token as IAM signs it; the defaults are a valid payout-account proof for <see cref="_account"/>.</summary>
    private string Proof(Guid? subject = null, string purpose = "payout-account", string audience = IamStepUpVerifier.Audience, string type = IamStepUpVerifier.TokenType,
        int ageSeconds = 0, int lifetimeSeconds = 300, RSA? key = null)
    {
        var issued = DateTimeOffset.UtcNow.AddSeconds(-ageSeconds).ToUnixTimeSeconds();
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "iam", Audience = audience, TokenType = type,
            SigningCredentials = new(new RsaSecurityKey(key ?? Iam) { KeyId = "k1" }, SecurityAlgorithms.RsaSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = (subject ?? _account).ToString("D"), ["purpose"] = purpose, ["jti"] = Guid.NewGuid().ToString("D"),
                ["iat"] = issued, ["nbf"] = issued, ["exp"] = issued + lifetimeSeconds
            }
        });
    }

    private Task<bool> Verify(string? proof) => Verifier().VerifyAsync(proof, _account, "payout-account", default);

    [Fact]
    public async Task FreshProofIsAccepted() => Assert.True(await Verify(Proof()));

    [Fact]
    public async Task AnythingElseIsRejected()
    {
        Assert.False(await Verify(Proof(subject: Guid.NewGuid())));
        Assert.False(await Verify(Proof(purpose: "other")));
        Assert.False(await Verify(Proof(audience: "bizconnect-api")));
        Assert.False(await Verify(Proof(type: "JWT")));
        Assert.False(await Verify(Proof(ageSeconds: 400)));
        Assert.False(await Verify(Proof(lifetimeSeconds: 3600)));
        Assert.False(await Verify(Proof(key: RSA.Create(2048))));
        Assert.False(await Verify(null));
    }
}
