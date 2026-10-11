using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class QuotaPolicyTests
{
    [Fact]
    public async Task PrivatePolicyUsesPurchasedQuota_IgnoresLegacyOverrides_AndPinsServiceScopeAndTenant()
    {
        using var rsa = RSA.Create(2048);
        await using var host = new PlatformTenantWebApplicationFactory(true);
        host.ConfigureIntegration = b => {
            b.UseSetting("CompanyQuotaAuthentication:Issuer", "quota-tests");
            b.UseSetting("CompanyQuotaAuthentication:KeyId", "company-quota-tests");
            b.UseSetting("CompanyQuotaAuthentication:PublicKeyPem", rsa.ExportSubjectPublicKeyInfoPem());
        };
        host.Clock.SetUtcNow(new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero));
        using var sa = host.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(host, sa, sa);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var term = db.TenantSubscriptions.Single(s => s.TenantId == setup.TenantId);
            foreach (var code in new[] { ImplementedCatalog.MembershipActivation, ImplementedCatalog.EventCreation })
            {
                var feature = FeatureDefinition.Create(code, code, null, BizConnect.PlatformTenant.Domain.Enums.CatalogStatus.ACTIVE);
                db.FeatureDefinitions.Add(feature);
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO plan_version_features (plan_version_id, feature_id) VALUES ({term.PlanVersionId}, {feature.FeatureId})");
            }
            await db.SaveChangesAsync();
        }
        var route = $"/api/internal/quotas/tenants/{setup.TenantId:D}/ACTIVE_MEMBERS";
        using var endUser = host.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        Assert.Equal(HttpStatusCode.Unauthorized, (await endUser.GetAsync(route)).StatusCode);
        using var machine = host.CreateClient();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(setup.TenantId));
        var policy = (await machine.GetFromJsonAsync<QuotaPolicy>(route))!;
        Assert.True(policy.Operational); Assert.Equal(100, policy.LimitValue);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var unmapped = await scope.ServiceProvider.GetRequiredService<IQuotaPolicyReader>().ReadAsync(setup.TenantId, "EVENTS_PER_MONTH", default);
            Assert.True(unmapped.Operational); Assert.Null(unmapped.LimitValue);
        }
        Assert.Equal(TimeSpan.FromSeconds(10), policy.ValidUntil - policy.EvaluatedAt);
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.GetAsync($"/api/internal/quotas/tenants/{Guid.NewGuid():D}/ACTIVE_MEMBERS")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.GetAsync($"/api/internal/quotas/tenants/{setup.TenantId:D}/EVENTS_PER_MONTH")).StatusCode);
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(setup.TenantId, "wrong.scope"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await machine.GetAsync(route)).StatusCode);
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(setup.TenantId));
        var boundary = host.Clock.GetUtcNow().AddSeconds(3);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            db.TenantQuotaOverrides.Add(TenantQuotaOverride.Create(setup.TenantId, setup.QuotaId, 2, "Temporary", host.Clock.GetUtcNow(), boundary, Guid.NewGuid(), host.Clock.GetUtcNow()));
            await db.SaveChangesAsync();
        }
        policy = (await machine.GetFromJsonAsync<QuotaPolicy>(route))!;
        Assert.Equal(100, policy.LimitValue);
        Assert.Equal(policy.EvaluatedAt.AddSeconds(10), policy.ValidUntil);
        host.Clock.SetUtcNow(boundary);
        Assert.Equal(100, (await machine.GetFromJsonAsync<QuotaPolicy>(route))!.LimitValue);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            host.Clock.SetUtcNow(db.TenantSubscriptions.Single(s => s.TenantId == setup.TenantId).EndsAt);
        }
        policy = (await machine.GetFromJsonAsync<QuotaPolicy>(route))!;
        Assert.False(policy.Operational); Assert.Null(policy.LimitValue);

        // Membership access is now basic in every operational subscription even without
        // a feature mapping; the ACTIVE_MEMBERS limit still applies.
        host.Clock.SetUtcNow(boundary);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var featureId = await db.FeatureDefinitions.Where(f => f.Code == ImplementedCatalog.MembershipActivation).Select(f => f.FeatureId).SingleAsync();
            db.PlanVersionFeatures.RemoveRange(await db.PlanVersionFeatures.Where(f => f.FeatureId == featureId).ToArrayAsync());
            await db.SaveChangesAsync();
            var reader = scope.ServiceProvider.GetRequiredService<IQuotaPolicyReader>();
            Assert.True((await reader.ReadAsync(setup.TenantId, "ACTIVE_MEMBERS", default)).Operational);
            Assert.Equal(100, (await reader.ReadAsync(setup.TenantId, "ACTIVE_MEMBERS", default)).LimitValue);
            Assert.True((await reader.ReadAsync(setup.TenantId, "EVENTS_PER_MONTH", default)).Operational);
        }

        string Token(Guid tenant, string scope = "platform.quota.read")
        {
            var epoch = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor {
                Issuer = "quota-tests", Audience = "platform-tenant-service", TokenType = "JWT",
                Claims = new Dictionary<string, object> { ["sub"] = "company-membership-service", ["service"] = "company-membership-service", ["scope"] = scope,
                    ["tenant_id"] = tenant.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = epoch, ["nbf"] = epoch, ["exp"] = epoch + 120 },
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = "company-quota-tests", CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
            });
        }
    }
}
