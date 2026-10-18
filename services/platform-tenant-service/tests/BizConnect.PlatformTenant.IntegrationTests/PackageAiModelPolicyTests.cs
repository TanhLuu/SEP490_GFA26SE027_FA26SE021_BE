using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.AiAdministration;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class PackageAiModelPolicyTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        { Converters = { new JsonStringEnumConverter() } };

    [PostgreSqlFact]
    public async Task OrderedModelsPersistInImmutableVersions_AndInvalidSelectionsAreRejectedAtomically()
    {
        await using var host = new PlatformTenantWebApplicationFactory(true);
        host.ConfigureIntegration = builder => builder.ConfigureServices(services =>
            services.AddSingleton<IAiAdministrationClient, Catalog>());
        using var sa = host.CreateAuthenticatedClient(superAdmin: true);
        var policy = new PlanAiModel[] { new("local", "chat1"), new("local", "chat2") };
        var config = new PlanConfigurationRequest(120000, BillingPeriod.YEARLY, host.Clock.GetUtcNow().AddDays(-1),
            null, [new("AI_ACCESS", [new("AI_TOKENS_PER_DAY", 1000), new("AI_TOKENS_PER_MONTH", 10000), new("AI_OUTPUT_TOKENS", 256)])], AiModels: policy);
        const string route = "/api/admin/platform/plans";
        foreach (var invalid in new[] { Array.Empty<PlanAiModel>(), new[] { policy[0], policy[0] },
                     new[] { new PlanAiModel("local", "embedding") }, new[] { new PlanAiModel("missing", "chat1") } })
        {
            using var rejected = await sa.PostAsJsonAsync(route,
                new CreatePlatformPlanRequest(null, "Invalid", null, CatalogStatus.ACTIVE, config with { AiModels = invalid }), Json);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        }
        using var omitted = await sa.PostAsJsonAsync(route,
            new CreatePlatformPlanRequest(null, "Omitted", null, CatalogStatus.ACTIVE, config with { AiModels = null }), Json);
        Assert.Equal(HttpStatusCode.BadRequest, omitted.StatusCode);
        using var create = await sa.PostAsJsonAsync(route,
            new CreatePlatformPlanRequest(null, "Package", null, CatalogStatus.ACTIVE, config), Json);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var plan = (await create.Content.ReadFromJsonAsync<PlatformPlanResponse>(Json))!;
        Assert.Equal(policy, plan.Configuration!.AiModels);
        Assert.Equal(1000, plan.Configuration.Quotas.Single(q => q.Code == "AI_TOKENS_PER_DAY").LimitValue);
        Assert.Equal(256, plan.Configuration.Quotas.Single(q => q.Code == "AI_OUTPUT_TOKENS").LimitValue);
        var reversed = policy.Reverse().ToArray();
        var update = config with { AiModels = reversed, EffectiveFrom = null, ExpectedPlanVersionId = plan.Configuration.PlanVersionId };
        using var response = await sa.PutAsJsonAsync(route + $"/{plan.PlanId}",
            new UpdatePlatformPlanRequest("Package", null, CatalogStatus.ACTIVE, update), Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var latest = (await response.Content.ReadFromJsonAsync<PlatformPlanResponse>(Json))!;
        Assert.Equal(reversed, latest.Configuration!.AiModels);
        Assert.NotEqual(plan.Configuration.PlanVersionId, latest.Configuration.PlanVersionId);
        var detail = (await sa.GetFromJsonAsync<PlatformPlanDetailResponse>(route + $"/{plan.PlanId}", Json))!;
        Assert.Equal(policy, detail.Versions.Single(v => v.PlanVersionId == plan.Configuration.PlanVersionId).AiModels);
        Assert.Equal(2, detail.Versions.Count);
        Assert.All(detail.Versions, v => Assert.Equal(10000, v.Quotas.Single(q => q.Code == "AI_TOKENS_PER_MONTH").LimitValue));
        ((Catalog)host.Services.GetRequiredService<IAiAdministrationClient>()).Enabled = false;
        using var invalidAfterDisable = await sa.PutAsJsonAsync(route + $"/{plan.PlanId}",
            new UpdatePlatformPlanRequest("Rejected", null, CatalogStatus.ACTIVE,
                update with { PriceAmount = 999, ExpectedPlanVersionId = latest.Configuration.PlanVersionId }), Json);
        Assert.Equal(HttpStatusCode.BadRequest, invalidAfterDisable.StatusCode);
        using var statusOnly = await sa.PutAsJsonAsync(route + $"/{plan.PlanId}",
            new UpdatePlatformPlanRequest("Renamed", null, CatalogStatus.INACTIVE,
                update with { ExpectedPlanVersionId = latest.Configuration.PlanVersionId }), Json);
        Assert.Equal(HttpStatusCode.OK, statusOnly.StatusCode);
        Assert.Equal(latest.Configuration.PlanVersionId, (await statusOnly.Content.ReadFromJsonAsync<PlatformPlanResponse>(Json))!.Configuration!.PlanVersionId);
    }

    internal sealed class Catalog : IAiAdministrationClient
    {
        public bool Enabled = true;
        private readonly Guid _provider = Guid.NewGuid();
        public Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
        {
            var now = DateTimeOffset.UtcNow;
            object result = operation == AiAdminOperation.Providers
                ? new[] { new AiProviderResponse(_provider, "local", "Local", "LOCAL", "OPENAI_COMPATIBLE", "http://localhost:11434", false, null, Enabled, now, now) }
                : new[] { Model("chat1", "CHAT"), Model("chat2", "CHAT"), Model("embedding", "EMBEDDING") };
            return Task.FromResult(result);
        }
        private AiModelResponse Model(string code, string kind) => new(Guid.NewGuid(), _provider, code, code, code,
            kind, 4096, 512, Enabled, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
    }
}
