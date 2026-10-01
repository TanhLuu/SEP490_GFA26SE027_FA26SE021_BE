using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Infrastructure;
using BizConnect.IAM.Infrastructure.Security;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OtpNet;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Mfa;
public sealed class MfaAdapterTests
{
    private static MfaEncryptionOptions Keys() => new()
    {
        ActiveKeyVersion = "v1",
        Keys = new()
        {
            ["v1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        }
    };
    [Fact]
    [Trait("Suite", "Infrastructure")]
    public void Mfa_cryptography_binds_encrypted_secrets_and_validates_totp_window()
    {
        Scenario("roundtrip");
        Scenario("tag");
        Scenario("account");
        Scenario("key");
        void Scenario(string mutation)
        {
            var options = Keys();
            using var protector = new AesMfaSecretProtector(options);
            var secret = RandomNumberGenerator.GetBytes(20);
            var account = Guid.NewGuid();
            var factor = Guid.NewGuid();
            var encrypted = protector.Encrypt(factor, account, secret);
            Assert.Equal(49, encrypted.Ciphertext.Length);
            Assert.False(encrypted.Ciphertext.SequenceEqual(secret));
            Assert.NotEqual(encrypted.Ciphertext, protector.Encrypt(factor, account, secret).Ciphertext);
            if (mutation == "roundtrip")
            {
                Assert.Equal(secret, protector.Decrypt(factor, account, encrypted.Ciphertext, "v1"));
                return;
            }

            if (mutation == "tag")
                encrypted.Ciphertext[13] ^= 1;
            if (mutation == "ciphertext")
                encrypted.Ciphertext[29] ^= 1;
            if (mutation == "nonce")
                encrypted.Ciphertext[1] ^= 1;
            if (mutation == "envelope")
                encrypted.Ciphertext[0] = 99;
            if (mutation == "account")
                account = Guid.NewGuid();
            if (mutation == "factor")
                factor = Guid.NewGuid();
            using var wrongKey = new AesMfaSecretProtector(Keys());
            Assert.ThrowsAny<CryptographicException>(() => (mutation == "key" ? wrongKey : protector).Decrypt(factor, account, encrypted.Ciphertext, mutation == "version" ? "missing" : "v1"));
        }

        AssertTotpValidationWindowAndSafeSetup();
        AssertRecoveryCodeEntropyAndNormalization();
    }

    private void AssertTotpValidationWindowAndSafeSetup()
    {
        Scenario(-2, false);
        Scenario(0, true);
        Scenario(1, true);
        Scenario(2, false);
        void Scenario(int delta, bool valid)
        {
            var service = new TotpService(new());
            var secret = service.GenerateSecret();
            var now = DateTimeOffset.FromUnixTimeSeconds(1800000000);
            var code = new Totp(secret).ComputeTotp(now.AddSeconds(delta * 30).UtcDateTime);
            var step = service.Verify(secret, code, now);
            Assert.Equal(valid, step is not null);
            if (valid)
                Assert.Equal(now.AddSeconds(delta * 30), step);
            Assert.Null(service.Verify(secret, "invalid", now));
            var setup = service.Setup(Guid.NewGuid(), "plus+tag@example.test", secret);
            Assert.Equal(secret, Base32Encoding.ToBytes(setup.ManualKey));
            Assert.Contains("plus%2Btag%40example.test", setup.OtpauthUri);
            Assert.DoesNotContain(setup.ManualKey, setup.ToString()!);
        }
    }

    private void AssertRecoveryCodeEntropyAndNormalization()
    {
        var service = new RecoveryCodeService(new() { RecoveryCodeCount = 10 });
        var codes = service.Generate();
        Assert.Equal(10, codes.Count);
        Assert.Equal(10, codes.Select(x => x.RawToken).Distinct().Count());
        foreach (var code in codes)
        {
            Assert.Equal(32, code.RawToken.Replace("-", "").Length);
            Assert.Equal(32, code.Hash.Length);
            Assert.Equal(code.Hash, service.Hash("  " + code.RawToken.ToLowerInvariant() + "  "));
            Assert.NotEqual(Convert.ToHexString(code.Hash), code.RawToken.Replace("-", ""));
        }

        Assert.NotEqual(codes[0].Hash, codes[1].Hash);
        Assert.Null(service.Hash("bad"));
    }
}
