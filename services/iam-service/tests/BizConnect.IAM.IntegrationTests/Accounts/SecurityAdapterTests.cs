using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Accounts;
// Unit-level adapter tests live here to preserve UnitTests -> Domain/Application references.
public sealed class SecurityAdapterTests
{
    [Fact]
    [Trait("Suite", "Infrastructure")]
    public void Password_and_opaque_token_representations_preserve_secret_security()
    {
        var hasher = new AccountPasswordHasher(Options.Create(new PasswordHasherOptions()));
        const string password = " ExamplePass42 ";
        var hash = hasher.HashPassword(password);
        Assert.NotEqual(password, hash);
        Assert.NotEqual(hash, hasher.HashPassword(password));
        Assert.Equal(PasswordVerification.Success, hasher.Verify(hash, password));
        Assert.Equal(PasswordVerification.Failed, hasher.Verify(hash, password.Trim()));
        Assert.Equal(PasswordVerification.Failed, hasher.Verify(hash, "WrongPassword42"));
        Assert.Equal("ASPNETCORE_IDENTITY_PBKDF2_V3", hasher.Algorithm);
        AssertOpaqueTokenEntropyAndHashing();
    }

    private void AssertOpaqueTokenEntropyAndHashing()
    {
        var service = new SecureTokenService();
        var first = service.Generate();
        var second = service.Generate();
        Assert.NotEqual(first.RawToken, second.RawToken);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", first.RawToken);
        Assert.Equal(32, Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlDecode(first.RawToken).Length);
        Assert.Equal(32, first.Hash.Length);
        Assert.Equal(first.Hash, service.Hash(first.RawToken));
        Assert.NotEqual(first.Hash, second.Hash);
        Assert.NotEqual(first.RawToken, Convert.ToBase64String(first.Hash));
        Assert.DoesNotContain(first.RawToken, first.ToString());
    }
}
