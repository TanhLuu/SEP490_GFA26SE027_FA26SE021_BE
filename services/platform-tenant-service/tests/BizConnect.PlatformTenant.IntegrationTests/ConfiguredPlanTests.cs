using System.Net;
using BizConnect.PlatformTenant.Application.AiAdministration;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class ConfiguredPlanTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        { Converters = { new JsonStringEnumConverter() } };

    [PostgreSqlFact]
    public async Task OneSaveCreatesCompletePackage_EditChangesAllBenefits_AndStaleSaveIsAtomic()
    {
        await using var host = new PlatformTenantWebApplicationFactory(true);
        host.ConfigureIntegration = builder => builder.ConfigureServices(services => services.AddSingleton<IAiAdministrationClient, PackageAiModelPolicyTests.Catalog>());
        using var sa = host.CreateAuthenticatedClient(superAdmin: true);
        using var ordinary = host.CreateAuthenticatedClient();
        var config = Configuration(host.Clock.GetUtcNow().AddDays(-1)) with { BillingPeriod = BillingPeriod.YEARLY };
        using var denied = await ordinary.PostAsJsonAsync("/api/admin/platform/plans", new CreatePlatformPlanRequest(null, "Package", null, CatalogStatus.ACTIVE, config), Json);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var create = await sa.PostAsJsonAsync("/api/admin/platform/plans", new CreatePlatformPlanRequest(null, "Package", null, CatalogStatus.ACTIVE, config), Json);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var plan = (await create.Content.ReadFromJsonAsync<PlatformPlanResponse>(Json))!;
        Assert.StartsWith("PLAN_", plan.Code);
        Assert.Equal(120000, plan.Configuration!.PriceAmount);
        Assert.Equal(3, Assert.Single(plan.Configuration.Quotas,q=>q.Code=="ACTIVE_MEMBERS").LimitValue);
        Assert.Equal(2, plan.Configuration.Features.Count);
        var route = $"/api/admin/platform/plans/{plan.PlanId}";
        var wrongPeriod = config with { BillingPeriod = BillingPeriod.MONTHLY, EffectiveFrom = null,
            ExpectedPlanVersionId = plan.Configuration.PlanVersionId };
        using var invalidEdit = await sa.PutAsJsonAsync(route, new UpdatePlatformPlanRequest("Must not persist", null, CatalogStatus.INACTIVE, wrongPeriod), Json);
        Assert.Equal(HttpStatusCode.BadRequest, invalidEdit.StatusCode);
        using var invalidVersion = await sa.PostAsJsonAsync(route + "/versions", new CreatePlanVersionRequest
            { PriceAmount = 90000, BillingPeriod = BillingPeriod.MONTHLY, EffectiveFrom = host.Clock.GetUtcNow() }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, invalidVersion.StatusCode);
        var unchanged = (await sa.GetFromJsonAsync<PlatformPlanDetailResponse>(route, Json))!;
        Assert.Equal("Package", unchanged.Name); Assert.Equal(CatalogStatus.ACTIVE, unchanged.Status);
        Assert.Equal(BillingPeriod.YEARLY, Assert.Single(unchanged.Versions).BillingPeriod);
        var changed = config with { PriceAmount = 240000, BillingPeriod = BillingPeriod.YEARLY, EffectiveFrom = null,
            ExpectedPlanVersionId = plan.Configuration.PlanVersionId,
            Features = [new("EVENT_CREATION", [new("EVENTS_PER_MONTH", 7)])], AiModels = [] };
        using var update = await sa.PutAsJsonAsync(route, new UpdatePlatformPlanRequest("Updated", "All settings", CatalogStatus.INACTIVE, changed), Json);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = (await update.Content.ReadFromJsonAsync<PlatformPlanResponse>(Json))!;
        Assert.Equal(2, updated.Configuration!.VersionNo);
        Assert.Equal(BillingPeriod.YEARLY, updated.Configuration.BillingPeriod);
        Assert.Equal("EVENT_CREATION", Assert.Single(updated.Configuration.Features).Code);
        Assert.Equal(7, Assert.Single(updated.Configuration.Quotas).LimitValue);
        using var stale = await sa.PutAsJsonAsync(route, new UpdatePlatformPlanRequest("Stale name", null, CatalogStatus.ACTIVE, changed), Json);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var detail = (await sa.GetFromJsonAsync<PlatformPlanDetailResponse>(route, Json))!;
        Assert.Equal("Updated", detail.Name); Assert.Equal(CatalogStatus.INACTIVE, detail.Status);
        Assert.Equal(2, detail.Versions.Count);
        // Status-only changes keep the configuration identity and financial snapshot.
        using var statusOnly = await sa.PutAsJsonAsync(route, new UpdatePlatformPlanRequest("Updated", null, CatalogStatus.ACTIVE,
            changed with { ExpectedPlanVersionId = updated.Configuration.PlanVersionId }), Json);
        Assert.Equal(HttpStatusCode.OK, statusOnly.StatusCode);
        Assert.Equal(updated.Configuration.PlanVersionId, (await statusOnly.Content.ReadFromJsonAsync<PlatformPlanResponse>(Json))!.Configuration!.PlanVersionId);
    }

    [PostgreSqlFact]
    public async Task InvalidQuotaAssociationCreatesNeitherPackageNorDefinitions()
    {
        await using var host = new PlatformTenantWebApplicationFactory(true);
        host.ConfigureIntegration = builder => builder.ConfigureServices(services => services.AddSingleton<IAiAdministrationClient, PackageAiModelPolicyTests.Catalog>());
        using var sa = host.CreateAuthenticatedClient(superAdmin: true);
        var config = Configuration(host.Clock.GetUtcNow()) with { Features = [new("AI_ACCESS", [new("ACTIVE_MEMBERS", 3)])] };
        using var response = await sa.PostAsJsonAsync("/api/admin/platform/plans", new CreatePlatformPlanRequest(null, "Invalid", null, CatalogStatus.ACTIVE, config), Json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Empty(db.PlatformPlans); Assert.Empty(db.PlanVersions); Assert.Empty(db.FeatureDefinitions); Assert.Empty(db.QuotaDefinitions);
    }

    [PostgreSqlFact]
    public async Task EditingAndStoppingSalePreservePurchasedTermPriceBenefitsAndExpiry()
    {
        await using var host = new PlatformTenantWebApplicationFactory(true);
        host.ConfigureIntegration = builder => builder.ConfigureServices(services => services.AddSingleton<IAiAdministrationClient, PackageAiModelPolicyTests.Catalog>());
        host.Clock.SetUtcNow(new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero));
        using var sa = host.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(host, sa, sa, true);
        Guid planId, originalVersion; DateTimeOffset ends;
        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var subscription = db.TenantSubscriptions.Single(s => s.TenantId == setup.TenantId);
            originalVersion = subscription.PlanVersionId; ends = subscription.EndsAt;
            planId = db.PlanVersions.Single(v => v.PlanVersionId == originalVersion).PlanId;
            // Represent the data migration's retained implicit rights on this isolated fixture.
            foreach (var code in new[] { ImplementedCatalog.MembershipActivation, ImplementedCatalog.EventCreation })
            {
                var feature = await db.FeatureDefinitions.SingleOrDefaultAsync(f=>f.Code==code) ?? FeatureDefinition.Create(code, code, null, CatalogStatus.ACTIVE);
                if(db.Entry(feature).State==EntityState.Detached) db.FeatureDefinitions.Add(feature);
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO plan_version_features (plan_version_id, feature_id) VALUES ({originalVersion}, {feature.FeatureId}) ON CONFLICT DO NOTHING");
            }
        }
        var config = Configuration(null) with { ExpectedPlanVersionId = originalVersion, PriceAmount = 99000 };
        using var response = await sa.PutAsJsonAsync($"/api/admin/platform/plans/{planId}", new UpdatePlatformPlanRequest("Changed", null, CatalogStatus.INACTIVE, config), Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sa.GetAsync($"/api/platform/plans/{planId}")).StatusCode);
        using var tenant = host.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        var effective = (await tenant.GetFromJsonAsync<EffectiveEntitlementsResponse>($"/api/tenants/{setup.TenantId}/entitlements", Json))!;
        Assert.True(effective.Features.Single(f => f.Code == "VOTING").OperationalEnabled);
        var quotas = (await tenant.GetFromJsonAsync<EffectiveQuotasResponse>($"/api/tenants/{setup.TenantId}/quotas", Json))!;
        Assert.Equal(100, quotas.Quotas.Single(q => q.Code == "ACTIVE_MEMBERS").LimitValue);
        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var subscription = await db.TenantSubscriptions.SingleAsync(s => s.TenantId == setup.TenantId);
            Assert.Equal(originalVersion, subscription.PlanVersionId); Assert.Equal(ends, subscription.EndsAt);
            Assert.Equal(10000m, (await db.PlanVersions.SingleAsync(v => v.PlanVersionId == originalVersion)).PriceAmount);
            var reader = scope.ServiceProvider.GetRequiredService<IQuotaPolicyReader>();
            var membershipPolicy = await reader.ReadAsync(setup.TenantId, "ACTIVE_MEMBERS", default);
            Assert.True(membershipPolicy.Operational); Assert.Equal(100, membershipPolicy.LimitValue);
            Assert.True((await reader.ReadAsync(setup.TenantId, "EVENTS_PER_MONTH", default)).Operational);
        }
        host.Clock.SetUtcNow(ends);
        using var expiredScope = host.Services.CreateScope();
        Assert.False((await expiredScope.ServiceProvider.GetRequiredService<IQuotaPolicyReader>().ReadAsync(setup.TenantId, "ACTIVE_MEMBERS", default)).Operational);
    }

    private static PlanConfigurationRequest Configuration(DateTimeOffset? from) =>
        new(120000, BillingPeriod.MONTHLY, from, null,
            [new("MEMBERSHIP_ACTIVATION", [new("ACTIVE_MEMBERS", 3)]), new("AI_ACCESS", [new("AI_QUESTIONS_PER_MEMBER_MONTH",100)])], AiModels: [new("local", "chat1")]);
}
