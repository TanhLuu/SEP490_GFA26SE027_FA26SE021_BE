using System.Security.Cryptography;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.Infrastructure.Security;
using BizConnect.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.IAM.IntegrationTests.Fixtures;

public sealed class TestClock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance(TimeSpan duration) => now += duration;
}
public sealed class TestSigningKeys : IRsaSigningKeys, IDisposable
{
    private readonly RSA rsa = RSA.Create(2048);
    public RsaSecurityKey PrivateKey { get; }
    public RsaSecurityKey PublicKey { get; }
    public string PublicPem => rsa.ExportSubjectPublicKeyInfoPem();
    public TestSigningKeys() { PrivateKey = new(rsa) { KeyId = "integration-key" }; PublicKey = PrivateKey; }
    public void Dispose() => rsa.Dispose();
}
/// <summary>Stands in for Platform-Tenant: every association is active.</summary>
public sealed class ActiveTenants : ITenantMutationGate
{
    public Task<string?> DenialAsync(Guid tenantId, CancellationToken ct) => Task.FromResult<string?>(null);
}
public sealed class IntegrationWebApplicationFactory(PostgreSqlFixture fixture) : WebApplicationFactory<Program>
{
    public TestClock Clock { get; } = new();
    public TestSigningKeys Keys { get; } = new();
    public TestMessages Messages { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.ConnectionString);
        builder.UseSetting("ConnectionStrings:DatabaseAdmin", fixture.Container.GetConnectionString());
        builder.UseSetting("Database:AutoMigrate", "true");
        foreach (var key in new[] { "Redis:Cache:Enabled", "Redis:Control:Enabled", "Redis:Sessions:Enabled", "RabbitMQ:Enabled" })
            builder.UseSetting(key, "false");
        var keyValue = Convert.ToBase64String(new byte[32]);
        builder.UseSetting("PersonalData:CurrentKeyVersion", "v1");
        builder.UseSetting("PersonalData:Keys:v1", keyValue);
        builder.UseSetting("PersonalData:IndexKey", keyValue);
        builder.UseSetting("MfaEncryption:ActiveKeyVersion", "v1");
        builder.UseSetting("MfaEncryption:Keys:v1", keyValue);
        builder.UseSetting("Jwt:Issuer", "integration-iam");
        builder.UseSetting("Jwt:Audience", "integration-client");
        builder.UseSetting("Jwt:KeyId", "integration-key");
        builder.UseSetting("LoginSecurity:MaxFailedAttempts", "5");
        builder.UseSetting("LoginSecurity:LockoutDuration", "00:15:00");
        builder.UseSetting("PlatformServiceAuthentication:Issuer", "integration-platform");
        builder.UseSetting("PlatformServiceAuthentication:KeyId", "integration-key");
        builder.UseSetting("PlatformServiceAuthentication:PublicKeyPem", Keys.PublicPem);
        builder.ConfigureTestServices(services =>
        {
            foreach (var descriptor in services.Where(x => x.ServiceType == typeof(IHostedService)
                && x.ImplementationType != typeof(OwnedDatabaseStartup<IAMDbContext>)).ToArray())
                services.Remove(descriptor);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IRsaSigningKeys>();
            services.AddSingleton<IRsaSigningKeys>(_ => Keys);
            services.RemoveAll<IAccountActionMessageSender>();
            services.AddSingleton<IAccountActionMessageSender>(Messages);
            services.RemoveAll<IStaffWelcomeMessageSender>();
            services.AddSingleton<IStaffWelcomeMessageSender>(Messages);
            services.RemoveAll<ITenantMutationGate>();
            services.AddSingleton<ITenantMutationGate, ActiveTenants>();
        });
    }
}
