using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush;

// FN-055-03 Enable/disable push and register/revoke Android devices
public sealed class FcmCredentialRulesTests
{
    private static string Account(int keyBits = 2048)
    {
        using var rsa = RSA.Create(keyBits);
        return JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["type"] = "service_account", ["project_id"] = "bizconnect-prod",
            ["client_email"] = "push@bizconnect-prod.iam.gserviceaccount.com", ["private_key"] = rsa.ExportPkcs8PrivateKeyPem()
        });
    }

    [Fact, UnitCase("FN-055-03", "UTCID07", "B", Pre = "None", Input = "1024-bit private key (minimum 2048)", Return = "Rejected",
        Exception = "InvalidOperationException FCM_PRIVATE_KEY_INVALID")]
    public void FN055_03_UTCID07_WeakKeyIsRejected() =>
        Assert.Equal("FCM_PRIVATE_KEY_INVALID", Assert.Throws<InvalidOperationException>(() => FcmCredentialRules.ReadServiceAccount(Account(1024))).Message);
}
