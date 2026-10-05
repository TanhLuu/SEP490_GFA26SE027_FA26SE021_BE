using System.Security.Cryptography;
using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.IAM.IntegrationTests.Authentication;

public sealed class TestSigningKeys : IRsaSigningKeys, IDisposable
{
    private readonly RSA _rsa = RSA.Create(2048);
    public RsaSecurityKey PrivateKey { get; }
    public RsaSecurityKey PublicKey { get; }
    public TestSigningKeys()
    {
        PrivateKey = new RsaSecurityKey(_rsa) { KeyId = "test-key" };
        PublicKey = new RsaSecurityKey(_rsa.ExportParameters(false)) { KeyId = "test-key" };
    }
    public void Dispose() => _rsa.Dispose();
}
public static class TestAuthenticationConfiguration
{
    public static void WithTestAuthentication(this IWebHostBuilder builder)
    {
        builder.UseSetting("AuthorizationSeed:Enabled", "false");
        builder.UseSetting("Messaging:Enabled", "false");
        builder.UseSetting("BootstrapSuperAdmin:Enabled", "false");
        builder.UseSetting("Jwt:Issuer", "https://iam.test");
        builder.UseSetting("Jwt:Audience", "bizconnect.test");
        builder.UseSetting("Jwt:KeyId", "test-key");
        builder.UseSetting("MfaEncryption:ActiveKeyVersion", "test-v1");
        builder.UseSetting("MfaEncryption:Keys:test-v1", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("MfaRateLimit:PermitLimit", "10000");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IRsaSigningKeys>();
            services.AddSingleton<IRsaSigningKeys, TestSigningKeys>();
        });
    }
}
