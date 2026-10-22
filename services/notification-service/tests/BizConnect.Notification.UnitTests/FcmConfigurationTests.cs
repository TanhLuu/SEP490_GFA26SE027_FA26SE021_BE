using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.Notification.API.Controllers;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Infrastructure.Push;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BizConnect.Notification.UnitTests;

public sealed class FcmConfigurationTests
{
    [Fact]
    public void Imported_credentials_require_a_private_RSA_key_and_only_service_account_identity()
    {
        using var rsa = RSA.Create(2048);
        var key = rsa.ExportPkcs8PrivateKeyPem();
        var material = FcmCredentialRules.ReadServiceAccount(JsonSerializer.Serialize(new {
            type = "service_account", project_id = "sample-project", client_email = "sender@sample-project.iam.gserviceaccount.com",
            private_key = key, token_uri = "http://untrusted.invalid/credential", universe_domain = "untrusted.invalid"}));
        Assert.Equal("sample-project", material.ProjectId);
        Assert.Equal(key, material.PrivateKey);
        Assert.DoesNotContain("untrusted", JsonSerializer.Serialize(material));
        Assert.DoesNotContain(key, material.ToString());
        Assert.DoesNotContain(key, new SaveFcmConfiguration(null, material.ProjectId, material.ClientEmail, key, true).ToString());
        Assert.DoesNotContain(key, new FcmRuntimeConfiguration(true, material.ProjectId, "test", material).ToString());
        Assert.Throws<AdminFault>(() => FcmCredentialRules.Validate(material.ProjectId, material.ClientEmail, rsa.ExportSubjectPublicKeyInfoPem()));
    }
    [Fact]
    public void Wrong_JSON_is_refused_without_echoing_its_contents()
    {
        string[] documents = ["{\"project_info\":{}}", "{\"type\":\"external_account\"}", "null", "[]", "not json"];
        Assert.Multiple(documents.Select(json => (Action)(() =>
        {
            var error = Assert.Throws<AdminFault>(() => FcmCredentialRules.ReadServiceAccount(json));
            Assert.Equal("FCM_SERVICE_ACCOUNT_INVALID", error.Code);
        })).ToArray());
    }
    [Fact]
    public void Invalid_keys_and_identity_are_rejected()
    {
        Assert.Equal("FCM_PRIVATE_KEY_INVALID", Assert.Throws<AdminFault>(() =>
            FcmCredentialRules.Validate("sample-project", "sender@sample-project.iam.gserviceaccount.com", "fake-private-marker")).Code);
        Assert.Equal("FCM_SERVICE_ACCOUNT_INVALID", Assert.Throws<AdminFault>(() =>
            FcmCredentialRules.Validate("bad project", "user@example.test", "fake-private-marker")).Code);
    }
    [Fact]
    public void Stored_credentials_are_encrypted_and_wrong_key_rings_fail_closed()
    {
        using var rsa = RSA.Create(2048);
        var material = FcmCredentialRules.Validate("sample-project", "sender@sample-project.iam.gserviceaccount.com", rsa.ExportPkcs8PrivateKeyPem());
        var protection = new FcmCredentialProtection(new EphemeralDataProtectionProvider());
        var ciphertext = protection.Protect(material);
        Assert.DoesNotContain("PRIVATE KEY", Encoding.UTF8.GetString(ciphertext));
        Assert.Equal(material, protection.Unprotect(ciphertext));
        var error = Assert.Throws<AdminFault>(() => new FcmCredentialProtection(new EphemeralDataProtectionProvider()).Unprotect(ciphertext));
        Assert.Equal("FCM_CREDENTIAL_UNAVAILABLE", error.Code);
        Assert.DoesNotContain(material.PrivateKey, error.ToString());
    }
    [Fact]
    public void Administration_is_platform_admin_only_and_responses_are_not_cacheable()
    {
        var type = typeof(FcmConfigurationController);
        Assert.Equal(NotificationAuthentication.AdminPolicy, Assert.Single(type.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>()).Policy);
        Assert.True(Assert.Single(type.GetCustomAttributes(typeof(ResponseCacheAttribute), true).Cast<ResponseCacheAttribute>()).NoStore);
        var view = new FcmConfigurationView(true, true, "DATABASE", "sample-project", "sender@sample-project.iam.gserviceaccount.com", true, 0, DateTimeOffset.UtcNow);
        var names = JsonSerializer.SerializeToElement(view).EnumerateObject().Select(p => p.Name).ToArray();
        Assert.DoesNotContain("PrivateKey", names);
        Assert.DoesNotContain("CredentialCiphertext", names);
    }
}
