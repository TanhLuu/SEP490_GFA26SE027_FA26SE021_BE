using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class PackageCapabilityTests
{
    [PostgreSqlTheory]
    [InlineData("B2BLookupAuthentication", "b2b-networking-service", "b2b.lookup.read", "tenant_id", "B2B_NETWORKING")]
    [InlineData("InsightsReadAuthentication", "insights-audit-service", "insights.read", "tenant", "ADVANCED_ANALYTICS")]
    public async Task ExistingMachineTrust_AcceptsOnlyItsTenantAndServiceCodes(string section, string service, string scope, string tenantClaim, string code)
    {
        using var rsa = RSA.Create(2048); await using var host = new PlatformTenantWebApplicationFactory(true);
        host.ConfigureIntegration = b => {
            b.UseSetting(section + ":Issuer", "group-tests"); b.UseSetting(section + ":KeyId", "group-tests");
            b.UseSetting(section + ":PublicKeyPem", rsa.ExportSubjectPublicKeyInfoPem());
        };
        var tenant = Guid.NewGuid(); var epoch = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor {
            Issuer = "group-tests", Audience = "platform-tenant-service", TokenType = "JWT",
            Claims = new Dictionary<string, object> { ["sub"] = service, ["service"] = service, ["scope"] = scope,
                [tenantClaim] = tenant.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = epoch, ["nbf"] = epoch, ["exp"] = epoch + 120 },
            SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = "group-tests", CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
        });
        using var client = host.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var route = $"/api/internal/package-capabilities/tenants/{tenant:D}/";
        var result = (await client.GetFromJsonAsync<PackageCapability>(route + code))!;
        Assert.False(result.IsEnabled); Assert.Equal(tenant, result.TenantId); Assert.Equal(code, result.Code);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(route + "MEMBERSHIP_ACTIVATION")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/internal/package-capabilities/tenants/{Guid.NewGuid():D}/{code}")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task MachineRead_BindsServiceTenantAndCapability_AndUsesPaidTermNotPackageSalesStatus()
    {
        using var rsa = RSA.Create(2048);
        await using var host = new PlatformTenantWebApplicationFactory(true);
        host.ConfigureIntegration = b => {
            b.UseSetting("CommunityLookupAuthentication:Issuer", "package-tests");
            b.UseSetting("CommunityLookupAuthentication:KeyId", "package-tests");
            b.UseSetting("CommunityLookupAuthentication:PublicKeyPem", rsa.ExportSubjectPublicKeyInfoPem());
        };
        host.Clock.SetUtcNow(new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero));
        using var sa = host.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(host, sa, sa);
        DateTimeOffset end;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var term = db.TenantSubscriptions.Single(s => s.TenantId == setup.TenantId);
            end = term.EndsAt;
            var feature = FeatureDefinition.Create("SURVEYS", "Surveys", null, CatalogStatus.ACTIVE);
            db.FeatureDefinitions.Add(feature); await db.SaveChangesAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO plan_version_features (plan_version_id, feature_id) VALUES ({term.PlanVersionId}, {feature.FeatureId})");
            var version = await db.PlanVersions.SingleAsync(v => v.PlanVersionId == term.PlanVersionId);
            var plan = await db.PlatformPlans.SingleAsync(p => p.PlanId == version.PlanId);
            plan.UpdateMetadata(plan.Name, plan.Description, CatalogStatus.INACTIVE);
            await db.SaveChangesAsync();
            var core = await scope.ServiceProvider.GetRequiredService<IPackageCapabilityReader>().ReadAsync(setup.TenantId, "MEMBERSHIP_ACTIVATION", default);
            Assert.True(core.IsEnabled); // No core plan mapping is required.
        }
        var prefix = $"/api/internal/package-capabilities/tenants/{setup.TenantId:D}";
        using var machine = host.CreateClient();
        machine.DefaultRequestHeaders.Authorization = new("Bearer", Token("community.lookup.read"));
        Assert.True((await machine.GetFromJsonAsync<PackageCapability>($"{prefix}/SURVEYS"))!.IsEnabled);
        // Allowed for Community but not in this plan; capabilities outside Community's allowlist are never read.
        Assert.False((await machine.GetFromJsonAsync<PackageCapability>($"{prefix}/VOTING"))!.IsEnabled);
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.GetAsync($"{prefix}/AI_ACCESS")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.GetAsync($"{prefix}/B2B_NETWORKING")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.GetAsync($"/api/internal/package-capabilities/tenants/{Guid.NewGuid():D}/SURVEYS")).StatusCode);
        machine.DefaultRequestHeaders.Authorization = new("Bearer", Token("wrong.scope"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await machine.GetAsync($"{prefix}/SURVEYS")).StatusCode);
        using var user = host.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        Assert.Equal(HttpStatusCode.Unauthorized, (await user.GetAsync($"{prefix}/SURVEYS")).StatusCode);
        machine.DefaultRequestHeaders.Authorization = new("Bearer", Token("community.lookup.read"));
        host.Clock.SetUtcNow(end.AddSeconds(-2));
        var last = (await machine.GetFromJsonAsync<PackageCapability>($"{prefix}/SURVEYS"))!;
        Assert.True(last.IsEnabled); Assert.Equal(end, last.ValidUntil);
        host.Clock.SetUtcNow(end);
        Assert.False((await machine.GetFromJsonAsync<PackageCapability>($"{prefix}/SURVEYS"))!.IsEnabled);

        string Token(string scope)
        {
            var epoch = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor {
                Issuer = "package-tests", Audience = "platform-tenant-service", TokenType = "JWT",
                Claims = new Dictionary<string, object> { ["sub"] = "community-event-service", ["service"] = "community-event-service",
                    ["scope"] = scope, ["tenant_id"] = setup.TenantId.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"),
                    ["iat"] = epoch, ["nbf"] = epoch, ["exp"] = epoch + 120 },
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = "package-tests", CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
            });
        }
    }
}
