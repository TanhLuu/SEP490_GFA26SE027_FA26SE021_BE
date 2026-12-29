using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.IdentityModel.JsonWebTokens;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.InsightsAudit.API.Security;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using BizConnect.InsightsAudit.Infrastructure.Persistence.Seeding;
using BizConnect.Contracts.Iam.V1;
using BizConnect.Persistence;
using Google.Protobuf;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.InsightsAudit.IntegrationTests.Fixtures;

public sealed class TestIamHandler : HttpMessageHandler
{
    public Guid Account { get; set; } = Guid.NewGuid();
    public Guid Tenant { get; set; } = Guid.NewGuid();
    public bool SuperAdmin { get; set; }
    public HashSet<string> Permissions { get; } = ["INSIGHTS_REPORT_READ", "INSIGHTS_EXPORT"];
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        IMessage reply;
        if (request.RequestUri!.AbsolutePath.EndsWith("/GetAccountProfile"))
            reply = new AccountProfileResponse { AccountId = Account.ToString(), Status = "ACTIVE", EmailVerifiedAt = DateTimeOffset.UtcNow.ToString("o") };
        else if (request.RequestUri.AbsolutePath.EndsWith("/GetEffectivePermissions"))
        {
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            var input = GetEffectivePermissionsRequest.Parser.ParseFrom(bytes.AsSpan(5).ToArray());
            var scope = new EffectivePermissionsResponse { ScopeType = input.ScopeType, ScopeId = input.ScopeId, MfaVerified = true };
            if (input.ScopeType == "TENANT" && input.ScopeId == Tenant.ToString("D"))
            { scope.Roles.Add(new RoleItem { Code = "STAFF", Type = "CUSTOM" }); scope.Permissions.AddRange(Permissions); }
            if (input.ScopeType == "PLATFORM" && SuperAdmin) scope.Roles.Add(new RoleItem { Code = "SUPER_ADMIN", Type = "SYSTEM" });
            reply = scope;
        }
        else throw new InvalidOperationException("Unexpected IAM RPC.");
        var payload = reply.ToByteArray(); var frame = new byte[payload.Length + 5];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1, 4), payload.Length); payload.CopyTo(frame, 5);
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Version = new Version(2, 0), Content = new ByteArrayContent(frame) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc"); response.TrailingHeaders.Add("grpc-status", "0"); return response;
    }
}

public sealed class TestFiles : IExportFiles
{
    private readonly Dictionary<string, byte[]> files = [];
    public Task WriteAsync(string key, byte[] bytes, CancellationToken ct) { files[key] = bytes.ToArray(); return Task.CompletedTask; }
    public Task<byte[]> ReadAsync(string key, CancellationToken ct) => Task.FromResult(files[key].ToArray());
    public void Delete(string key) => files.Remove(key);
}
public sealed class TestPackagePolicy : IInsightsPackagePolicy
{ public Task RequireAsync(Guid tenant, string code, CancellationToken ct) => Task.CompletedTask; }

public sealed class IntegrationWebApplicationFactory(PostgreSqlFixture fixture) : WebApplicationFactory<Program>
{
    private readonly RSA rsa = RSA.Create(2048);
    public TestIamHandler Iam { get; } = new();
    public string AccessToken()
    {
        var now = DateTimeOffset.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor {
            Issuer = "integration-iam", Audience = "integration-client",
            Subject = new ClaimsIdentity(new[] { new Claim("sub", Iam.Account.ToString()), new Claim("sid", Guid.NewGuid().ToString()),
                new Claim("sst", Guid.NewGuid().ToString()), new Claim("jti", Guid.NewGuid().ToString()),
                new Claim("iat", now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64) }),
            IssuedAt = now.UtcDateTime, NotBefore = now.UtcDateTime, Expires = now.AddMinutes(10).UtcDateTime,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa) { KeyId = "integration-key" }, SecurityAlgorithms.RsaSha256) });
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.ConnectionString);
        builder.UseSetting("Database:AutoMigrate", "true");
        foreach (var key in new[] { "Redis:Cache:Enabled", "Redis:Control:Enabled", "RabbitMQ:Enabled" }) builder.UseSetting(key, "false");
        builder.UseSetting("InsightsUserAuthentication:Issuer", "integration-iam"); builder.UseSetting("InsightsUserAuthentication:Audience", "integration-client");
        builder.UseSetting("InsightsUserAuthentication:KeyId", "integration-key"); builder.UseSetting("InsightsUserAuthentication:IamBaseUrl", "https://iam.integration.test/");
        builder.UseSetting("InsightsUserAuthentication:AllowedAuthority", "iam.integration.test"); builder.UseSetting("InsightsUserAuthentication:PublicKeyPem", rsa.ExportSubjectPublicKeyInfoPem());
        builder.ConfigureTestServices(services =>
        {
            foreach (var d in services.Where(x => x.ServiceType == typeof(IHostedService)
                && x.ImplementationType != typeof(OwnedDatabaseStartup<InsightsAuditDbContext>)
                && x.ImplementationType != typeof(InsightsAuditSeedServiceStartup)).ToArray()) services.Remove(d);
            services.RemoveAll<IamUserAuthority>(); services.AddScoped(sp => new IamUserAuthority(new HttpClient(Iam), sp.GetRequiredService<IConfiguration>()));
            services.RemoveAll<IInsightsPackagePolicy>(); services.AddSingleton<IInsightsPackagePolicy, TestPackagePolicy>();
            services.RemoveAll<IExportFiles>(); services.AddSingleton<IExportFiles, TestFiles>();
        });
    }
    protected override void Dispose(bool disposing) { base.Dispose(disposing); if (disposing) rsa.Dispose(); }
}
