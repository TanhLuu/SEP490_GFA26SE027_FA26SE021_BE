using System.Net;
using System.Net.Http.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.PlatformTenant.IntegrationTests.Fixtures;
public sealed class TestIamHandler : HttpMessageHandler
{
    public Guid AccountId { get; } = Guid.NewGuid();
    public Guid? Tenant { get; set; }
    public bool SuperAdmin { get; set; }
    public string[] Permissions { get; set; } = [];
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.RequestUri!.AbsolutePath == "/api/accounts/me")
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
                { accountId = AccountId, status = "ACTIVE", emailVerifiedAt = DateTimeOffset.UtcNow }) });
        var platform = request.RequestUri.Query.Contains("scopeType=PLATFORM");
        var granted = !platform && Tenant is { } id && request.RequestUri.Query.Contains(id.ToString("D"));
        object[] roles = platform && SuperAdmin ? [new { code = "SUPER_ADMIN", type = "SYSTEM" }]
            : granted ? [new { code = "STAFF", type = "CUSTOM" }] : [];
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
        { scopeType = platform ? "PLATFORM" : "TENANT", scopeId = platform ? (Guid?)null : Tenant,
          roles, permissions = granted ? Permissions : Array.Empty<string>(), mfaVerified = true }) });
    }
}
public sealed class TestTenantStorage : ITenantStorageProvisioner
{
    public int Calls { get; private set; }
    public Task EnsureReadyAsync(Guid tenantId, CancellationToken ct) { Calls++; return Task.CompletedTask; }
    public Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenantId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<TenantStorageServiceStatus>>([]);
}
/// <summary>Stands in for IAM when an association is created: the administrator is the signed-in test account.</summary>
public sealed class TestAdministratorProvisioning(TestIamHandler iam) : IAdministratorProvisioning
{
    public Task<ProvisionedAdministrator> ProvisionAsync(Guid command, Guid tenant, Guid actor, string email, string name, CancellationToken ct) =>
        Task.FromResult(new ProvisionedAdministrator(iam.AccountId, true));
}
public sealed class IntegrationWebApplicationFactory(PostgreSqlFixture fixture) : WebApplicationFactory<Program>
{
    private readonly RSA rsa = RSA.Create(2048);
    private readonly DirectoryInfo files = Directory.CreateTempSubdirectory("bizconnect-tests-");
    public TestIamHandler Iam { get; } = new();
    public TestTenantStorage Storage { get; } = new();
    public string AccessToken()
    {
        var now = DateTimeOffset.UtcNow;
        var token = new JwtSecurityToken("integration-iam", "integration-client",
            new[] { new Claim("sub", Iam.AccountId.ToString()), new Claim("sid", Guid.NewGuid().ToString()),
                new Claim("sst", Guid.NewGuid().ToString()), new Claim("jti", Guid.NewGuid().ToString()),
                new Claim("iat", now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64) },
            now.UtcDateTime, now.AddMinutes(10).UtcDateTime,
            new SigningCredentials(new RsaSecurityKey(rsa) { KeyId = "integration-key" }, SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.ConnectionString);
        builder.UseSetting("ConnectionStrings:DatabaseAdmin", fixture.Container.GetConnectionString());
        builder.UseSetting("Database:AutoMigrate", "true");
        builder.UseSetting("PrivateFileStorage:RootPath", files.FullName);
        foreach (var key in new[] { "Redis:Cache:Enabled", "Redis:Control:Enabled", "RabbitMQ:Enabled" }) builder.UseSetting(key, "false");
        var keyValue = Convert.ToBase64String(new byte[32]);
        builder.UseSetting("PersonalData:CurrentKeyVersion", "v1"); builder.UseSetting("PersonalData:Keys:v1", keyValue);
        builder.UseSetting("PersonalData:IndexKey", keyValue);
        builder.UseSetting("Jwt:Issuer", "integration-iam"); builder.UseSetting("Jwt:Audience", "integration-client");
        builder.UseSetting("Jwt:KeyId", "integration-key"); builder.UseSetting("Jwt:UseJwks", "false");
        builder.UseSetting("Jwt:IamBaseUrl", "https://iam.integration.test/");
        builder.UseSetting("Jwt:PublicKeyPem", rsa.ExportSubjectPublicKeyInfoPem());
        builder.UseSetting("TenantSites:ReservedSubdomains:0", "admin");
        builder.ConfigureTestServices(services =>
        {
            foreach (var descriptor in services.Where(x => x.ServiceType == typeof(IHostedService)
                && x.ImplementationType != typeof(OwnedDatabaseStartup<PlatformTenantDbContext>)).ToArray()) services.Remove(descriptor);
            services.RemoveAll<IamUserClient>();
            services.AddScoped(sp => new IamUserClient(new HttpClient(Iam), sp.GetRequiredService<IHttpContextAccessor>(), sp.GetRequiredService<IOptions<JwtOptions>>()));
            services.RemoveAll<IAdministratorProvisioning>(); services.AddSingleton<IAdministratorProvisioning>(new TestAdministratorProvisioning(Iam));
            services.RemoveAll<ITenantStorageProvisioner>(); services.AddSingleton<ITenantStorageProvisioner>(Storage);
            // The document catalog lives in Company & Membership; tests read a fixed list.
            services.RemoveAll<BizConnect.PlatformTenant.Application.Features.AssociationVerification.IAssociationDocumentCatalog>();
            services.AddSingleton<BizConnect.PlatformTenant.Application.Features.AssociationVerification.IAssociationDocumentCatalog>(new StubDocumentCatalog());
        });
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        rsa.Dispose();
        if (files.Exists) files.Delete(recursive: true);
    }
}

public sealed class StubDocumentCatalog : BizConnect.PlatformTenant.Application.Features.AssociationVerification.IAssociationDocumentCatalog
{
    public Task<IReadOnlyList<BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationDocumentType>> ListAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationDocumentType>>(
            [new("ESTABLISHMENT", "Quyết định thành lập", null, true)]);
}
