using System.Net;
using BizConnect.PlatformTenant.Application.AiAdministration;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class CatalogHardeningTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    [PostgreSqlFact]
    public async Task ImplementedCatalog_ValidatesMappingsAndUnits_AndReferencedDefinitionsCannotBeDeleted()
    {
        await using var host = new PlatformTenantWebApplicationFactory(true);
        host.ConfigureIntegration = builder => builder.ConfigureServices(services => services.AddSingleton<IAiAdministrationClient, PackageAiModelPolicyTests.Catalog>());
        using var sa = host.CreateAuthenticatedClient(superAdmin: true);
        using var user = host.CreateAuthenticatedClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/platform/catalog-capabilities")).StatusCode);
        var catalog = await sa.GetFromJsonAsync<ImplementedCatalogResponse>("/api/admin/platform/catalog-capabilities", Json);
        Assert.Equal(new[] { "ADVANCED_ANALYTICS", "AI_ACCESS", "B2B_NETWORKING", "EVENT_CREATION", "MEMBERSHIP_ACTIVATION", "REPORT_EXPORT", "SURVEYS", "VOTING" }, catalog!.Features.Select(x => x.Code).Order(StringComparer.Ordinal));
        Assert.Equal(new[] { "ACTIVE_MEMBERS", "EVENTS_PER_MONTH", "AI_OUTPUT_TOKENS", "AI_TOKENS_PER_DAY", "AI_TOKENS_PER_MONTH" }, catalog.Quotas.Select(x => x.Code));
        Assert.Equal(new[] { BillingPeriod.MONTHLY, BillingPeriod.YEARLY }, catalog.BillingPeriods.Select(period => period.Code));
        Assert.Equal(HttpStatusCode.BadRequest, (await sa.PostAsJsonAsync("/api/admin/platform/features", new CreateFeatureDefinitionRequest("FAKE", "Fake", null, CatalogStatus.ACTIVE), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await sa.PostAsJsonAsync("/api/admin/platform/quotas", new CreateQuotaDefinitionRequest("FAKE", "Fake", "x", null), Json)).StatusCode);
        var feature = await Create<FeatureDefinitionResponse>(sa, "features", new CreateFeatureDefinitionRequest("AI_ACCESS", "AI", null, CatalogStatus.ACTIVE));
        var quota = await Create<QuotaDefinitionResponse>(sa, "quotas", new CreateQuotaDefinitionRequest("ACTIVE_MEMBERS", "Members", "wrong", null));
        Assert.Equal("hội viên", quota.Unit);
        var plan = await Create<PlatformPlanResponse>(sa, "plans", new CreatePlatformPlanRequest("CATALOG_TEST", "Catalog", null, CatalogStatus.ACTIVE));
        var start = host.Clock.GetUtcNow().AddDays(-1);
        var route = $"/api/admin/platform/plans/{plan.PlanId}/versions";
        var invalidQuota = new CreatePlanVersionRequest { PriceAmount = 100000, BillingPeriod = BillingPeriod.MONTHLY, EffectiveFrom = start, Quotas = [new(quota.QuotaId, 1.5m)] };
        Assert.Equal(HttpStatusCode.BadRequest, (await sa.PostAsJsonAsync(route, invalidQuota, Json)).StatusCode);
        var legacyFlag = new { priceAmount = 100000, billingPeriod = "MONTHLY", effectiveFrom = start, features = new[] { new { featureId = feature.FeatureId, isEnabled = false } } };
        Assert.Equal(HttpStatusCode.BadRequest, (await sa.PostAsJsonAsync(route, legacyFlag, Json)).StatusCode);
        var v1 = await PostVersion(sa, route, start, [new(feature.FeatureId)], [new(quota.QuotaId, 2)]);
        var v2 = await PostVersion(sa, route, start.AddDays(2), [], []);
        Assert.DoesNotContain("currency", JsonSerializer.Serialize(v1, Json));
        Assert.DoesNotContain("currency", JsonSerializer.Serialize(new CreatePlanVersionRequest(), Json));
        Assert.DoesNotContain("isEnabled", JsonSerializer.Serialize(v1.Features, Json));
        Assert.Single(v1.Features); Assert.Empty(v2.Features);
        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            Assert.Null(db.Model.FindEntityType(typeof(PlanVersion))!.FindProperty("Currency"));
            Assert.Null(db.Model.FindEntityType(typeof(PlanVersionFeature))!.FindProperty("IsEnabled"));
        }
        Assert.Equal(1, v1.VersionNo); Assert.Equal(2, v2.VersionNo);
        Assert.Equal(HttpStatusCode.Conflict, (await sa.DeleteAsync($"/api/admin/platform/features/{feature.FeatureId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await sa.DeleteAsync($"/api/admin/platform/quotas/{quota.QuotaId}")).StatusCode);
        await sa.PutAsJsonAsync($"/api/admin/platform/plans/{plan.PlanId}", new UpdatePlatformPlanRequest("Catalog", null, CatalogStatus.INACTIVE), Json);
        Assert.Equal(HttpStatusCode.NotFound, (await sa.GetAsync($"/api/platform/plans/{plan.PlanId}")).StatusCode);
        var detail = await sa.GetFromJsonAsync<PlatformPlanDetailResponse>($"/api/admin/platform/plans/{plan.PlanId}", Json);
        Assert.Equal(2, detail!.Versions.Count);
        var unused = await Create<FeatureDefinitionResponse>(sa, "features", new CreateFeatureDefinitionRequest("VOTING", "Voting", null, CatalogStatus.ACTIVE));
        Assert.Equal(HttpStatusCode.NoContent, (await sa.DeleteAsync($"/api/admin/platform/features/{unused.FeatureId}")).StatusCode);
        var core = await Create<FeatureDefinitionResponse>(sa, "features", new CreateFeatureDefinitionRequest("MEMBERSHIP_ACTIVATION", "Basic membership", null, CatalogStatus.ACTIVE));
        Assert.Equal(HttpStatusCode.BadRequest, (await sa.DeleteAsync($"/api/admin/platform/features/{core.FeatureId}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await sa.PutAsJsonAsync($"/api/admin/platform/features/{core.FeatureId}",
            new UpdateFeatureDefinitionRequest("Basic membership", null, CatalogStatus.INACTIVE), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.DeleteAsync($"/api/admin/platform/quotas/{quota.QuotaId}")).StatusCode);
    }
    private static async Task<T> Create<T>(HttpClient client, string path, object body)
    {
        using var response = await client.PostAsJsonAsync("/api/admin/platform/" + path, body, Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }
    private static async Task<PlanVersionResponse> PostVersion(HttpClient client, string route, DateTimeOffset at,
        CreatePlanVersionFeatureRequest[] features, CreatePlanVersionQuotaRequest[] quotas)
    {
        using var response = await client.PostAsJsonAsync(route, new CreatePlanVersionRequest { PriceAmount = 100000, BillingPeriod = BillingPeriod.MONTHLY, EffectiveFrom = at, Features = features, Quotas = quotas, AiModels = features.Length > 0 ? [new("local", "chat1")] : [] }, Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PlanVersionResponse>(Json))!;
    }
}
