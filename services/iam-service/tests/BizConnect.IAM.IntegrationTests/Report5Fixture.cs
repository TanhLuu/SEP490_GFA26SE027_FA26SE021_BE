using Microsoft.EntityFrameworkCore;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.Report5;
using BizConnect.IAM.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
namespace BizConnect.IAM.IntegrationTests;

public sealed class Report5Fixture : Report5Postgres<IAMDbContext>
{
    public override IAMDbContext Open() => new(new DbContextOptionsBuilder<IAMDbContext>().UseNpgsql(ConnectionString).Options);
    public Report5Api Api() => new(ConnectionString, Report5Api.DirectoryFor("iam-service", "BizConnect.IAM.API"), services =>
    {
        services.RemoveAll<IRsaSigningKeys>();
        services.AddSingleton<IRsaSigningKeys, FixtureKeys>();
        services.PostConfigure<JwtOptions>(x => { x.Issuer = "https://report5.invalid"; x.Audience = "report5"; x.KeyId = "report5-ephemeral"; });
    });
    private sealed class FixtureKeys : IRsaSigningKeys, IDisposable
    {
        private readonly RSA rsa = RSA.Create(2048);
        public RsaSecurityKey PrivateKey { get; }
        public RsaSecurityKey PublicKey { get; }
        public FixtureKeys() { PrivateKey = new(rsa) { KeyId = "report5-ephemeral" }; PublicKey = new(rsa.ExportParameters(false)) { KeyId = "report5-ephemeral" }; }
        public void Dispose() => rsa.Dispose();
    }
}
