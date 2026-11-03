using System.Security.Cryptography;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations;

// FN-056-01 View, save and activate email configuration (stored SMTP password)
public sealed class CredentialCipherTests
{
    private readonly CredentialCipher _cipher = new(new FakeCredentialKeys());
    private readonly Guid _configuration = Guid.NewGuid();

    [Fact, UnitCase("FN-056-01", "UTCID09", "N", Pre = "Key k1 is current", Input = "protect then unprotect 'app-password'",
        Return = "Original password back; ciphertext does not contain it")]
    public void FN056_01_UTCID09_ProtectedPasswordRoundTrips()
    {
        var protectedValue = _cipher.Protect("app-password", _configuration);

        Assert.DoesNotContain("app-password", System.Text.Encoding.UTF8.GetString(protectedValue.Ciphertext));
        Assert.Equal("app-password", _cipher.Unprotect(protectedValue.Ciphertext, protectedValue.KeyVersion, _configuration));
    }

    [Fact, UnitCase("FN-056-01", "UTCID10", "A", Pre = "Password protected for configuration A", Input = "unprotect as configuration B",
        Return = "Refused", Exception = "CryptographicException")]
    public void FN056_01_UTCID10_CiphertextIsBoundToItsConfiguration()
    {
        var protectedValue = _cipher.Protect("app-password", _configuration);

        Assert.ThrowsAny<CryptographicException>(() => _cipher.Unprotect(protectedValue.Ciphertext, protectedValue.KeyVersion, Guid.NewGuid()));
    }
}
