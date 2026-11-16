using System.Security.Cryptography;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.Infrastructure.Security;
using BizConnect.Testing.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.IAM.IntegrationTests;

/// <summary>Disposable IAM database plus the real API pipeline signed with an ephemeral RSA key.</summary>
public sealed class IamDatabase : IsolatedDatabase<IAMDbContext>
{
    public override IAMDbContext Open() => new(new DbContextOptionsBuilder<IAMDbContext>().UseNpgsql(ConnectionString).Options);
    public ServiceHost Api() => new(ConnectionString, ServiceHost.DirectoryFor("iam-service", "BizConnect.IAM.API"), services =>
    {
        services.RemoveAll<IRsaSigningKeys>();
        services.AddSingleton<IRsaSigningKeys, EphemeralKeys>();
        services.PostConfigure<JwtOptions>(x => { x.Issuer = "https://integration.invalid"; x.Audience = "integration"; x.KeyId = "integration-ephemeral"; });
    });
    private sealed class EphemeralKeys : IRsaSigningKeys, IDisposable
    {
        private readonly RSA rsa = RSA.Create(2048);
        public RsaSecurityKey PrivateKey { get; }
        public RsaSecurityKey PublicKey { get; }
        public EphemeralKeys() { PrivateKey = new(rsa) { KeyId = "integration-ephemeral" }; PublicKey = new(rsa.ExportParameters(false)) { KeyId = "integration-ephemeral" }; }
        public void Dispose() => rsa.Dispose();
    }
}
