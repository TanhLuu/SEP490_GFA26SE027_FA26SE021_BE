using System.Security.Cryptography;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailConfigurations;

// FN-056-01 View, save and activate/deactivate email configuration
public sealed class CredentialCipherTests
{
    private readonly CredentialCipher _cipher = new(new FakeCredentialKeys());
    private readonly Guid _configuration = Guid.NewGuid();

    [Fact, UnitCase("FN-056-01", "UTCID11", "A", Pre = "Password protected for configuration A", Input = "unprotect as configuration B",
        Return = "Refused", Exception = "CryptographicException")]
    public void FN056_01_UTCID11_CiphertextIsBoundToItsConfiguration()
    {
        var protectedValue = _cipher.Protect("app-password", _configuration);

        Assert.ThrowsAny<CryptographicException>(() => _cipher.Unprotect(protectedValue.Ciphertext, protectedValue.KeyVersion, Guid.NewGuid()));
    }
}
