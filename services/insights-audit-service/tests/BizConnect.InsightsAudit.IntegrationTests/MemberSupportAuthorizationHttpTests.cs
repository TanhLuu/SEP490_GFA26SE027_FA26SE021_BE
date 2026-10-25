using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.InsightsAudit.API.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests;

public sealed class MemberSupportAuthorizationHttpTests
{
    private sealed class SuperAdminIam(Guid account, Guid tenant) : HttpMessageHandler
    {
        public int PermissionReads;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Content?.Headers.ContentType?.MediaType == "application/grpc")
                return Task.FromResult(Reconciliation.Wire.Rpc(code: Grpc.Core.StatusCode.Unimplemented));
            Assert.NotNull(request.Headers.Authorization);
            object data;
            if (request.RequestUri!.AbsolutePath.EndsWith("/me", StringComparison.Ordinal))
                data = new { accountId = account, status = "ACTIVE", emailVerifiedAt = DateTimeOffset.UtcNow };
            else
            {
                PermissionReads++;
                data = new { scopeType = "TENANT", scopeId = tenant,
                    roles = new[] { new { code = "SUPER_ADMIN", type = "SYSTEM" } },
                    permissions = new[] { "INSIGHTS_REPORT_READ", "INSIGHTS_FINANCIAL_READ" }, mfaVerified = true };
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json") });
        }
    }

    [Theory]
    [InlineData("list")]
    [InlineData("queue")]
    [InlineData("status")]
    public async Task LiveSuperAdminAuthorityCannotAccessAnyMemberSupportEndpoint(string operation)
    {
        using var rsa = RSA.Create(2048);
        var account = Guid.NewGuid(); var tenant = Guid.NewGuid();
        var iam = new SuperAdminIam(account, tenant);
        // Authorization must stop before any database or owner-service access. No database is provisioned.
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Port=1;Database=insights_audit_db;Username=insights_audit_user;Timeout=1",
            ["TenantSchemas:Mode"] = "Shared",
            ["Redis:Cache:Enabled"] = "false",
            ["Redis:Control:Enabled"] = "false",
            ["Redis:RateLimits:Enabled"] = "false",
            ["InsightsUserAuthentication:Issuer"] = "urn:iam:member-support-test",
            ["InsightsUserAuthentication:Audience"] = "bizconnect",
            ["InsightsUserAuthentication:KeyId"] = "member-support-test",
            ["InsightsUserAuthentication:PublicKeyPem"] = rsa.ExportSubjectPublicKeyInfoPem(),
            ["InsightsUserAuthentication:IamBaseUrl"] = "https://iam.example/",
            ["InsightsUserAuthentication:AllowedAuthority"] = "iam.example"
        };
        await using var host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            foreach (var setting in settings) builder.UseSetting(setting.Key, setting.Value);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IHostedService>();
                services.AddTransient(sp => new IamUserAuthority(new HttpClient(iam, false), sp.GetRequiredService<IConfiguration>()));
            });
        });
        using var client = host.CreateClient(new() { AllowAutoRedirect = false });
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "urn:iam:member-support-test", Audience = "bizconnect",
            SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = "member-support-test" }, SecurityAlgorithms.RsaSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = account.ToString(), ["sid"] = Guid.NewGuid().ToString(), ["sst"] = Guid.NewGuid().ToString(),
                ["jti"] = Guid.NewGuid().ToString(), ["iat"] = now, ["nbf"] = now, ["exp"] = now + 300
            }
        });
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var route = $"/api/insights/tenants/{tenant}/engagement";
        using var response = operation switch
        {
            "queue" => await client.PostAsJsonAsync(route + $"/{Guid.NewGuid()}/ai-analysis", new { clientRequestId = Guid.NewGuid() }),
            "status" => await client.GetAsync(route + $"/ai-analysis/jobs/{Guid.NewGuid()}"),
            _ => await client.GetAsync(route)
        };
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("FORBIDDEN", body.RootElement.GetProperty("code").GetString());
        Assert.True(iam.PermissionReads > 0);
    }
}
