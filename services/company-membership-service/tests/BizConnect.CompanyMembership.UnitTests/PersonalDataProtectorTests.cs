using System.Security.Cryptography;
using BizConnect.Protection;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class PersonalDataProtectorTests
{
    private static PersonalDataProtector Ring(string current, params string[] versions) =>
        new(versions.ToDictionary(v => v, v => SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("key-" + v))), current,
            SHA256.HashData("index"u8.ToArray()));

    [Fact]
    public void Values_round_trip_with_random_nonces_and_are_bound_to_their_purpose()
    {
        var ring = Ring("v1", "v1");
        var first = ring.Protect("company.tax_id", "0312345678");
        var second = ring.Protect("company.tax_id", "0312345678");
        Assert.NotEqual(first, second);
        Assert.StartsWith("pd1:v1:", first);
        Assert.DoesNotContain("0312345678", first);
        Assert.Equal("0312345678", ring.Unprotect("company.tax_id", first));
        // A ciphertext moved to another column (purpose) or altered does not decrypt.
        Assert.ThrowsAny<CryptographicException>(() => ring.Unprotect("company.phone", first));
        var tampered = first[..^2] + (first[^2] == 'A' ? 'B' : 'A') + first[^1];
        Assert.ThrowsAny<CryptographicException>(() => ring.Unprotect("company.tax_id", tampered));
        // Plaintext written before protection is returned unchanged.
        Assert.Equal("0901234567", ring.Unprotect("company.phone", "0901234567"));
    }

    [Fact]
    public void Old_keys_still_decrypt_after_rotation_and_values_under_them_need_rewriting()
    {
        var old = Ring("v1", "v1").Protect("company.email", "a@b.vn");
        var rotated = Ring("v2", "v1", "v2");
        Assert.Equal("a@b.vn", rotated.Unprotect("company.email", old));
        Assert.True(rotated.NeedsProtection(old));
        Assert.True(rotated.NeedsProtection("a@b.vn"));
        Assert.False(rotated.NeedsProtection(rotated.Protect("company.email", "a@b.vn")));
        Assert.False(rotated.NeedsProtection(null));
        Assert.Throws<CryptographicException>(() => Ring("v3", "v3").Unprotect("company.email", old));
    }

    [Fact]
    public void Blind_index_is_deterministic_per_purpose_and_never_the_value()
    {
        var ring = Ring("v1", "v1");
        Assert.Equal(ring.Index("company.tax_id", "0312345678"), Ring("v9", "v9").Index("company.tax_id", "0312345678"));
        Assert.NotEqual(ring.Index("company.tax_id", "0312345678"), ring.Index("company.phone", "0312345678"));
        Assert.Matches("^[0-9a-f]{64}$", ring.Index("company.tax_id", "0312345678"));
    }

    [Fact]
    public void Configuration_is_validated_and_production_requires_keys()
    {
        var key = Convert.ToBase64String(new byte[32]);
        var valid = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["PersonalData:CurrentKeyVersion"] = "v1", ["PersonalData:Keys:v1"] = key, ["PersonalData:IndexKey"] = key }).Build();
        Assert.Equal("v1", PersonalDataProtector.FromConfiguration(valid)!.CurrentKeyVersion);
        var shortKey = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["PersonalData:CurrentKeyVersion"] = "v1", ["PersonalData:Keys:v1"] = Convert.ToBase64String(new byte[16]), ["PersonalData:IndexKey"] = key }).Build();
        Assert.Throws<InvalidOperationException>(() => PersonalDataProtector.FromConfiguration(shortKey));
        Assert.Null(PersonalDataProtector.FromConfiguration(new ConfigurationBuilder().Build()));
        var production = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["environment"] = "Production" }).Build();
        Assert.Throws<InvalidOperationException>(() => PersonalData.Configure(production));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void Application_hosts_cannot_encrypt_database_values_with_process_only_keys(string environment)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["ASPNETCORE_ENVIRONMENT"] = environment }).Build();
        Assert.Throws<InvalidOperationException>(() => PersonalData.Configure(config));
    }

    [Fact]
    public void Production_cannot_opt_into_ephemeral_test_keys()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["ASPNETCORE_ENVIRONMENT"] = "Production", ["PersonalData:AllowEphemeralTestKeys"] = "true" }).Build();
        Assert.Throws<InvalidOperationException>(() => PersonalData.Configure(config));
    }

    [Fact]
    public void Persisted_key_configuration_decrypts_values_in_a_fresh_protector_instance()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PersonalData:CurrentKeyVersion"] = "v1",
            ["PersonalData:Keys:v1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["PersonalData:IndexKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        }).Build();
        var beforeRestart = PersonalDataProtector.FromConfiguration(config)!;
        var stored = beforeRestart.Protect("platform.tenant.contact_email", "contact@example.test");
        var afterRestart = PersonalDataProtector.FromConfiguration(config)!;
        Assert.Equal("contact@example.test", afterRestart.Unprotect("platform.tenant.contact_email", stored));
        Assert.Equal(beforeRestart.Index("company.tax_id", "0312345678"), afterRestart.Index("company.tax_id", "0312345678"));
        Assert.False(afterRestart.Ephemeral);
    }
}
