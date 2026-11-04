using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.Report5;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class TenantFeatureSettingsTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private const string Permission = "TENANT_FEATURE_CONFIGURE";

    [Fact(DisplayName = "IT-PLATFORM-008: Signed SA requests persist a restriction for exactly one association and restore it without duplicate rows")]
    public async Task IT_PLATFORM_008_SuperAdminControlsOnlySelectedAssociation()
    {
        var (tenant, other) = await Seed();
        await WithClient("SUPER_ADMIN", tenant, async client =>
        {
            var path = $"/api/admin/tenants/{tenant}/feature-settings/AI_ACCESS";
            using var disabled = await client.PutAsJsonAsync(path, new { enabled = false });
            Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
            var result = await disabled.Content.ReadFromJsonAsync<EffectiveFeatureResponse>();
            Assert.False(result!.OperationalEnabled);
            Assert.True(result.PlatformEnabled);
            await using (var db = fixture.Open())
            {
                Assert.False((await db.TenantSettings.SingleAsync(x => x.TenantId == tenant)).IsEnabled);
                Assert.False(await db.TenantSettings.AnyAsync(x => x.TenantId == other));
            }
            using var restored = await client.PutAsJsonAsync(path, new { enabled = true });
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
            await using var read = fixture.Open();
            Assert.True((await read.TenantSettings.SingleAsync(x => x.TenantId == tenant)).IsEnabled);
        });
    }

    [Fact(DisplayName = "IT-PLATFORM-009: Live AA authority can read its association but cannot use admin writes, legacy writes or foreign tenant selectors")]
    public async Task IT_PLATFORM_009_AssociationAdminIsReadOnly()
    {
        var (tenant, other) = await Seed();
        await WithClient("ASSOCIATION_ADMIN", tenant, async client =>
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/tenants/{tenant}/feature-settings")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/admin/tenants/{tenant}/feature-settings/AI_ACCESS", new { enabled = false })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/tenants/{tenant}/feature-settings/AI_ACCESS", new { enabled = false })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/tenants/{other}/feature-settings")).StatusCode);
        });
        await using var db = fixture.Open();
        Assert.False(await db.TenantSettings.AnyAsync(x => x.TenantId == tenant));
    }

    [Fact(DisplayName = "IT-PLATFORM-010: Custom role named SUPER_ADMIN with a stale grant cannot bypass live IAM SYSTEM role checks")]
    public async Task IT_PLATFORM_010_CustomRoleCannotImpersonateSa()
    {
        var (tenant, _) = await Seed();
        await WithClient("CUSTOM", tenant, async client =>
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/admin/tenants/{tenant}/feature-settings")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/admin/tenants/{tenant}/feature-settings/AI_ACCESS", new { enabled = false })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/tenants/{tenant}/feature-settings")).StatusCode);
        });
        await using var db = fixture.Open();
        Assert.False(await db.TenantSettings.AnyAsync(x => x.TenantId == tenant));
    }

    private async Task<(Guid Tenant, Guid Other)> Seed()
    {
        var now = DateTimeOffset.UtcNow.AddMinutes(-5);
        await using var db = fixture.Open();
        var feature = await db.FeatureDefinitions.SingleOrDefaultAsync(x => x.Code == "AI_ACCESS");
        if (feature is null)
        {
            feature = FeatureDefinitionRules.Create("AI_ACCESS", "AI", null, CatalogStatus.ACTIVE);
            db.FeatureDefinitions.Add(feature);
        }
        var plan = PlatformPlanRules.Create("P" + Guid.NewGuid().ToString("N"), "Feature test", null, CatalogStatus.ACTIVE, now);
        var version = PlanVersionRules.Create(plan.PlanId, 1, 100000m, BillingPeriod.MONTHLY, now, null, now, [], []);
        version.Features.Add(new() { PlanVersionId = version.PlanVersionId, FeatureId = feature.FeatureId, Feature = feature });
        plan.Versions.Add(version);
        db.PlatformPlans.Add(plan);
        Guid AddTenant()
        {
            var tenant = TenantRules.CreatePending(Guid.NewGuid(), "T" + Guid.NewGuid().ToString("N")[..10], "Feature test association", Guid.NewGuid(), now);
            tenant.StartProvisioning(now);
            tenant.Activate(now);
            var term = TenantSubscriptionRules.CreateInitial(tenant.TenantId, version.PlanVersionId, BillingPeriod.MONTHLY, now);
            term.ConfirmVerifiedPayment(Guid.NewGuid(), now);
            term.Activate(now, BillingPeriod.MONTHLY);
            tenant.Subscriptions.Add(term);
            db.Tenants.Add(tenant);
            return tenant.TenantId;
        }
        var tenantId = AddTenant();
        var other = AddTenant();
        await db.SaveChangesAsync();
        return (tenantId, other);
    }

    // Exercise the actual JWT verification, IAM projection, authorization, handler and PostgreSQL store.
    // Only the remote IAM HTTP dependency is substituted; no authentication scheme is replaced.
    private async Task WithClient(string role, Guid tenant, Func<HttpClient, Task> run)
    {
        var actor = Guid.NewGuid();
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "feature-test" };
        using var initial = new Report5Api(fixture.ConnectionString, Report5Api.DirectoryFor("platform-tenant-service", "BizConnect.PlatformTenant.API"), services =>
        {
            services.RemoveAll<IamUserClient>();
            services.AddScoped(sp => new IamUserClient(new HttpClient(new IamStub(actor, tenant, role)),
                sp.GetRequiredService<IHttpContextAccessor>(), sp.GetRequiredService<IOptions<JwtOptions>>()));
        });
        using var app = initial.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Jwt:UseJwks", "false");
            builder.UseSetting("Jwt:Issuer", "https://feature-test.invalid");
            builder.UseSetting("Jwt:Audience", "feature-test");
            builder.UseSetting("Jwt:KeyId", key.KeyId);
            builder.UseSetting("Jwt:PublicKeyPem", rsa.ExportSubjectPublicKeyInfoPem());
            builder.UseSetting("Jwt:IamBaseUrl", "https://iam-test.invalid/");
        });
        using var client = app.CreateClient();
        var now = DateTime.UtcNow;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "https://feature-test.invalid", Audience = "feature-test", IssuedAt = now, NotBefore = now, Expires = now.AddMinutes(5),
            Subject = new ClaimsIdentity(new[] { "sub", "sid", "sst", "jti" }.Select(name => new Claim(name, name == "sub" ? actor.ToString() : Guid.NewGuid().ToString()))),
            SigningCredentials = new(key, SecurityAlgorithms.RsaSha256), TokenType = "JWT"
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await run(client);
    }

    private sealed class IamStub(Guid actor, Guid tenant, string role) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            object body;
            if (request.RequestUri!.AbsolutePath.EndsWith("/me"))
                body = new { accountId = actor, status = "ACTIVE", emailVerifiedAt = DateTimeOffset.UtcNow };
            else
            {
                var platform = request.RequestUri.Query.Contains("scopeType=PLATFORM");
                var owns = request.RequestUri.Query.Contains(tenant.ToString());
                object[] roles = platform ? role == "SUPER_ADMIN" ? [new { code = role, type = "SYSTEM" }] : []
                    : owns ? [new { code = role == "CUSTOM" ? "SUPER_ADMIN" : role, type = role == "CUSTOM" ? "CUSTOM" : "SYSTEM" }] : [];
                body = new { scopeType = platform ? "PLATFORM" : "TENANT", scopeId = platform ? (Guid?)null : Guid.Parse(request.RequestUri.Query.Split("scopeId=")[1]), roles,
                    permissions = new[] { Permission, "TENANT_FEATURE_READ" }, mfaVerified = true };
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) });
        }
    }
}
