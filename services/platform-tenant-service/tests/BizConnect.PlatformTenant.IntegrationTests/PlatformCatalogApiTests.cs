using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class PlatformCatalogApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    [Fact]
    public async Task Catalog_RejectsUnauthenticatedUser()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/platform/plans");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Catalog_AllowsAuthenticatedApplicant()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateAuthenticatedClient();

        using var response = await client.GetAsync("/api/platform/plans");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreatePlan_RejectsNormalUser()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateAuthenticatedClient();

        using var response = await PostAsync(
            client,
            "/api/admin/platform/plans",
            NewPlan("NORMAL_DENIED"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreatePlan_AllowsSuperAdmin()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);

        var (response, plan) = await CreatePlanAsync(admin, "  PRO  ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("PRO", plan.Code);
        Assert.Equal(CatalogStatus.ACTIVE, plan.Status);
    }

    [Fact]
    public async Task CreatePlan_WithDuplicateCode_ReturnsConflict()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        await CreatePlanAsync(admin, "DUPLICATE");

        using var response = await PostAsync(
            admin,
            "/api/admin/platform/plans",
            NewPlan("DUPLICATE"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(
            "stackTrace",
            await response.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateFeature_AllowsSuperAdmin()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);

        var (response, feature) = await CreateFeatureAsync(admin, "AI_ASSISTANT");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("AI_ASSISTANT", feature.Code);
    }

    [Fact]
    public async Task CreateQuota_AllowsSuperAdmin()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);

        var (response, quota) = await CreateQuotaAsync(admin, "MEMBER");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("ACCOUNT", quota.Unit);
    }

    [Fact]
    public async Task DuplicateFeatureAndQuotaCodes_ReturnConflict()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        await CreateFeatureAsync(admin, "DUPLICATE_FEATURE");
        await CreateQuotaAsync(admin, "DUPLICATE_QUOTA");

        using var duplicateFeature = await PostAsync(
            admin,
            "/api/admin/platform/features",
            new CreateFeatureDefinitionRequest(
                "DUPLICATE_FEATURE",
                "Duplicate",
                null,
                CatalogStatus.ACTIVE));
        using var duplicateQuota = await PostAsync(
            admin,
            "/api/admin/platform/quotas",
            new CreateQuotaDefinitionRequest(
                "DUPLICATE_QUOTA",
                "Duplicate",
                "ACCOUNT",
                null));

        Assert.Equal(HttpStatusCode.Conflict, duplicateFeature.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicateQuota.StatusCode);
    }

    [Fact]
    public async Task CreatePlanVersion_PersistsVersionFeaturesAndQuotas()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "VERSIONED");
        var (_, feature) = await CreateFeatureAsync(admin, "EVENT_MANAGEMENT");
        var (_, quota) = await CreateQuotaAsync(admin, "MEMBER_LIMIT");

        var response = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            feature.FeatureId,
            quota.QuotaId);
        var version = await ReadAsync<PlanVersionResponse>(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(version.Features);
        Assert.Single(version.Quotas);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(1, await dbContext.PlanVersions.CountAsync());
        Assert.Equal(1, await dbContext.PlanVersionFeatures.CountAsync());
        Assert.Equal(1, await dbContext.PlanVersionQuotas.CountAsync());
    }

    [Fact]
    public async Task CreatePlanVersion_WithUnknownFeature_DoesNotPersistPartialVersion()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "INVALID_FEATURE");

        using var response = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            Guid.NewGuid(),
            quotaId: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await CountVersionsAsync(factory));
    }

    [Fact]
    public async Task CreatePlanVersion_WithUnknownQuota_DoesNotPersistPartialVersion()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "INVALID_QUOTA");

        using var response = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            featureId: null,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await CountVersionsAsync(factory));
    }

    [Fact]
    public async Task CreatePlanVersion_WithDuplicateVersionNumber_ReturnsConflict()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "DUPLICATE_VERSION");
        using var first = await CreateVersionAsync(admin, plan.PlanId, 1, null, null);

        using var duplicate = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            null,
            null,
            DateTimeOffset.UtcNow.AddYears(2));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(1, await CountVersionsAsync(factory));
    }

    [Fact]
    public async Task CreatePlanVersion_WithOverlappingPeriod_ReturnsConflict()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "OVERLAP");
        var start = DateTimeOffset.UtcNow.AddDays(-1);
        using var first = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            null,
            null,
            start,
            start.AddMonths(2));

        using var overlapping = await CreateVersionAsync(
            admin,
            plan.PlanId,
            2,
            null,
            null,
            start.AddMonths(1),
            start.AddMonths(3));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, overlapping.StatusCode);
    }

    [Fact]
    public async Task CreateSuccessor_ClosesOpenPredecessorAndPreservesItsSnapshot()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "SUCCESSOR");
        var (_, feature) = await CreateFeatureAsync(admin, "SUCCESSOR_FEATURE");
        var (_, quota) = await CreateQuotaAsync(admin, "SUCCESSOR_QUOTA");
        var firstStart = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var successorStart = firstStart.AddMonths(1);
        using var firstResponse = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            feature.FeatureId,
            quota.QuotaId,
            firstStart);
        var firstCreated = await ReadAsync<PlanVersionResponse>(firstResponse);

        using var successorResponse = await CreateVersionAsync(
            admin,
            plan.PlanId,
            2,
            null,
            null,
            successorStart);
        using var applicant = factory.CreateAuthenticatedClient();
        var detail = await applicant.GetFromJsonAsync<PlatformPlanDetailResponse>(
            $"/api/platform/plans/{plan.PlanId}",
            JsonOptions);

        Assert.Equal(HttpStatusCode.Created, successorResponse.StatusCode);
        var predecessor = Assert.Single(detail!.Versions, version => version.VersionNo == 1);
        var successor = Assert.Single(detail.Versions, version => version.VersionNo == 2);
        Assert.Equal(successorStart, predecessor.EffectiveTo);
        Assert.Equal(successorStart, successor.EffectiveFrom);
        Assert.Equal(firstCreated.PriceAmount, predecessor.PriceAmount);
        Assert.Equal(firstCreated.Currency, predecessor.Currency);
        Assert.Equal(firstCreated.BillingPeriod, predecessor.BillingPeriod);
        Assert.Equal(firstCreated.EffectiveFrom, predecessor.EffectiveFrom);
        Assert.Equal(firstCreated.CreatedAt, predecessor.CreatedAt);
        Assert.Equal(feature.FeatureId, Assert.Single(predecessor.Features).FeatureId);
        Assert.Equal(quota.QuotaId, Assert.Single(predecessor.Quotas).QuotaId);
    }

    [Fact]
    public async Task CreateSuccessor_AfterClosedPredecessor_DoesNotChangeExistingEffectiveTo()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "CLOSED_PREDECESSOR");
        var firstStart = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var firstEnd = firstStart.AddMonths(1);
        var successorStart = firstEnd.AddDays(10);
        using var first = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            null,
            null,
            firstStart,
            firstEnd);

        using var successor = await CreateVersionAsync(
            admin,
            plan.PlanId,
            2,
            null,
            null,
            successorStart);
        using var applicant = factory.CreateAuthenticatedClient();
        var detail = await applicant.GetFromJsonAsync<PlatformPlanDetailResponse>(
            $"/api/platform/plans/{plan.PlanId}",
            JsonOptions);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, successor.StatusCode);
        Assert.Equal(
            firstEnd,
            Assert.Single(detail!.Versions, version => version.VersionNo == 1).EffectiveTo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task CreateSuccessor_WhenEffectiveFromIsNotLater_ReturnsConflict(int dayOffset)
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, $"NON_SUCCESSOR_{dayOffset}");
        var firstStart = new DateTimeOffset(2027, 1, 2, 0, 0, 0, TimeSpan.Zero);
        using var first = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            null,
            null,
            firstStart);

        using var invalid = await CreateVersionAsync(
            admin,
            plan.PlanId,
            2,
            null,
            null,
            firstStart.AddDays(dayOffset));

        Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
        using var scope = factory.Services.CreateScope();
        var stored = await scope.ServiceProvider
            .GetRequiredService<PlatformTenantDbContext>()
            .PlanVersions
            .SingleAsync();
        Assert.Null(stored.EffectiveTo);
    }

    [Fact]
    public async Task CreatePlanVersion_WithInactiveFeature_ReturnsBadRequest()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "INACTIVE_FEATURE_PLAN");
        var (_, feature) = await CreateFeatureAsync(admin, "INACTIVE_NEW_VERSION");
        using var update = await PutAsync(
            admin,
            $"/api/admin/platform/features/{feature.FeatureId}",
            new UpdateFeatureDefinitionRequest(
                feature.Name,
                feature.Description,
                CatalogStatus.INACTIVE));

        using var response = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            feature.FeatureId,
            null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await CountVersionsAsync(factory));
    }

    [Fact]
    public async Task HistoricalVersion_KeepsFeatureAndQuotaMappingsAfterFeatureBecomesInactive()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "HISTORICAL_MAPPING");
        var (_, feature) = await CreateFeatureAsync(admin, "HISTORICAL_FEATURE");
        var (_, quota) = await CreateQuotaAsync(admin, "HISTORICAL_QUOTA");
        using var created = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            feature.FeatureId,
            quota.QuotaId);
        using var update = await PutAsync(
            admin,
            $"/api/admin/platform/features/{feature.FeatureId}",
            new UpdateFeatureDefinitionRequest(
                feature.Name,
                feature.Description,
                CatalogStatus.INACTIVE));
        using var applicant = factory.CreateAuthenticatedClient();

        var detail = await applicant.GetFromJsonAsync<PlatformPlanDetailResponse>(
            $"/api/platform/plans/{plan.PlanId}",
            JsonOptions);

        var historical = Assert.Single(detail!.Versions);
        var mappedFeature = Assert.Single(historical.Features);
        Assert.Equal(feature.FeatureId, mappedFeature.FeatureId);
        Assert.Equal(CatalogStatus.INACTIVE, mappedFeature.Status);
        Assert.Equal(quota.QuotaId, Assert.Single(historical.Quotas).QuotaId);
    }

    [Fact]
    public async Task CreateSuccessor_WhenInsertFails_RollsBackPredecessorClose()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "ROLLBACK_SUCCESSOR");
        var firstStart = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using var first = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            null,
            null,
            firstStart);
        var invalidSuccessor = PlanVersion.Create(
            plan.PlanId,
            2,
            600000m,
            "VND",
            BillingPeriod.MONTHLY,
            firstStart.AddMonths(1),
            null,
            DateTimeOffset.UtcNow,
            [(Guid.NewGuid(), true)],
            []);

        await using (var failingScope = factory.Services.CreateAsyncScope())
        {
            var repository = failingScope.ServiceProvider
                .GetRequiredService<IPlatformCatalogRepository>();
            await Assert.ThrowsAsync<ConflictException>(() =>
                repository.AddPlanVersionAtomicAsync(invalidSuccessor, CancellationToken.None));
        }

        await using var verificationScope = factory.Services.CreateAsyncScope();
        var versions = await verificationScope.ServiceProvider
            .GetRequiredService<PlatformTenantDbContext>()
            .PlanVersions
            .AsNoTracking()
            .ToArrayAsync();
        var predecessor = Assert.Single(versions);
        Assert.Equal(1, predecessor.VersionNo);
        Assert.Null(predecessor.EffectiveTo);
    }

    [Fact]
    public async Task Catalog_UsesExclusiveEffectiveToAtSuccessorBoundary()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "BOUNDARY");
        var firstStart = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var boundary = firstStart.AddMonths(1);
        using var first = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            null,
            null,
            firstStart);
        using var successor = await CreateVersionAsync(
            admin,
            plan.PlanId,
            2,
            null,
            null,
            boundary);
        using var applicant = factory.CreateAuthenticatedClient();

        factory.Clock.SetUtcNow(boundary.AddTicks(-1));
        var before = await applicant.GetFromJsonAsync<PlatformPlanListItemResponse[]>(
            "/api/platform/plans",
            JsonOptions);
        factory.Clock.SetUtcNow(boundary);
        var atBoundary = await applicant.GetFromJsonAsync<PlatformPlanListItemResponse[]>(
            "/api/platform/plans",
            JsonOptions);

        Assert.Equal(1, Assert.Single(before!).Versions.Single().VersionNo);
        Assert.Equal(2, Assert.Single(atBoundary!).Versions.Single().VersionNo);
    }

    [Fact]
    public async Task PlanDetail_ReturnsPriceFeatureAndQuotaConfiguration()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "DETAIL");
        var (_, feature) = await CreateFeatureAsync(admin, "B2B_MATCHING");
        var (_, quota) = await CreateQuotaAsync(admin, "REQUEST_LIMIT");
        using var created = await CreateVersionAsync(
            admin,
            plan.PlanId,
            1,
            feature.FeatureId,
            quota.QuotaId);
        using var applicant = factory.CreateAuthenticatedClient();

        using var response = await applicant.GetAsync($"/api/platform/plans/{plan.PlanId}");
        var detail = await ReadAsync<PlatformPlanDetailResponse>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var version = Assert.Single(detail.Versions);
        Assert.Equal(500000m, version.PriceAmount);
        Assert.Equal("VND", version.Currency);
        Assert.True(Assert.Single(version.Features).IsEnabled);
        Assert.Equal(100m, Assert.Single(version.Quotas).LimitValue);
    }

    [Fact]
    public async Task Catalog_DoesNotReturnInactivePlans()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        await CreatePlanAsync(admin, "ACTIVE_PLAN");
        await CreatePlanAsync(admin, "INACTIVE_PLAN", CatalogStatus.INACTIVE);
        using var applicant = factory.CreateAuthenticatedClient();

        var plans = await applicant.GetFromJsonAsync<PlatformPlanListItemResponse[]>(
            "/api/platform/plans",
            JsonOptions);

        var plan = Assert.Single(plans!);
        Assert.Equal("ACTIVE_PLAN", plan.Code);
    }

    [Fact]
    public async Task AdminPlanList_CanFilterInactivePlans()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        await CreatePlanAsync(admin, "ACTIVE_ADMIN_LIST");
        await CreatePlanAsync(admin, "INACTIVE_ADMIN_LIST", CatalogStatus.INACTIVE);

        var plans = await admin.GetFromJsonAsync<PlatformPlanResponse[]>(
            "/api/admin/platform/plans?status=INACTIVE",
            JsonOptions);

        var plan = Assert.Single(plans!);
        Assert.Equal("INACTIVE_ADMIN_LIST", plan.Code);
        Assert.Equal(CatalogStatus.INACTIVE, plan.Status);
    }

    [Fact]
    public async Task Admin_CanUpdateOnlyMutablePlanFeatureAndQuotaMetadata()
    {
        await using var factory = CreateFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var (_, plan) = await CreatePlanAsync(admin, "UPDATE_PLAN");
        var (_, feature) = await CreateFeatureAsync(admin, "UPDATE_FEATURE");
        var (_, quota) = await CreateQuotaAsync(admin, "UPDATE_QUOTA");

        using var planResponse = await PutAsync(
            admin,
            $"/api/admin/platform/plans/{plan.PlanId}",
            new UpdatePlatformPlanRequest("Updated plan", null, CatalogStatus.INACTIVE));
        using var featureResponse = await PutAsync(
            admin,
            $"/api/admin/platform/features/{feature.FeatureId}",
            new UpdateFeatureDefinitionRequest(
                "Updated feature",
                null,
                CatalogStatus.INACTIVE));
        using var quotaResponse = await PutAsync(
            admin,
            $"/api/admin/platform/quotas/{quota.QuotaId}",
            new UpdateQuotaDefinitionRequest("Updated quota", "GB", null));

        var updatedPlan = await ReadAsync<PlatformPlanResponse>(planResponse);
        var updatedFeature = await ReadAsync<FeatureDefinitionResponse>(featureResponse);
        var updatedQuota = await ReadAsync<QuotaDefinitionResponse>(quotaResponse);
        Assert.Equal("UPDATE_PLAN", updatedPlan.Code);
        Assert.Equal(CatalogStatus.INACTIVE, updatedPlan.Status);
        Assert.Equal("UPDATE_FEATURE", updatedFeature.Code);
        Assert.Equal(CatalogStatus.INACTIVE, updatedFeature.Status);
        Assert.Equal("UPDATE_QUOTA", updatedQuota.Code);
        Assert.Equal("GB", updatedQuota.Unit);
    }

    private static PlatformTenantWebApplicationFactory CreateFactory() => new(useRelationalDatabase: true);

    private static CreatePlatformPlanRequest NewPlan(
        string code,
        CatalogStatus status = CatalogStatus.ACTIVE) =>
        new(code, $"{code} name", $"{code} description", status);

    private static async Task<(HttpResponseMessage Response, PlatformPlanResponse Plan)> CreatePlanAsync(
        HttpClient client,
        string code,
        CatalogStatus status = CatalogStatus.ACTIVE)
    {
        var response = await PostAsync(client, "/api/admin/platform/plans", NewPlan(code, status));
        return (response, await ReadAsync<PlatformPlanResponse>(response));
    }

    private static async Task<(HttpResponseMessage Response, FeatureDefinitionResponse Feature)>
        CreateFeatureAsync(HttpClient client, string code)
    {
        var response = await PostAsync(
            client,
            "/api/admin/platform/features",
            new CreateFeatureDefinitionRequest(
                code,
                $"{code} name",
                null,
                CatalogStatus.ACTIVE));
        return (response, await ReadAsync<FeatureDefinitionResponse>(response));
    }

    private static async Task<(HttpResponseMessage Response, QuotaDefinitionResponse Quota)>
        CreateQuotaAsync(HttpClient client, string code)
    {
        var response = await PostAsync(
            client,
            "/api/admin/platform/quotas",
            new CreateQuotaDefinitionRequest(code, $"{code} name", "ACCOUNT", null));
        return (response, await ReadAsync<QuotaDefinitionResponse>(response));
    }

    private static Task<HttpResponseMessage> CreateVersionAsync(
        HttpClient client,
        Guid planId,
        int versionNo,
        Guid? featureId,
        Guid? quotaId,
        DateTimeOffset? effectiveFrom = null,
        DateTimeOffset? effectiveTo = null) =>
        PostAsync(
            client,
            $"/api/admin/platform/plans/{planId}/versions",
            new CreatePlanVersionRequest
            {
                VersionNo = versionNo,
                PriceAmount = 500000m,
                Currency = "VND",
                BillingPeriod = BillingPeriod.MONTHLY,
                EffectiveFrom = effectiveFrom ?? DateTimeOffset.UtcNow.AddMinutes(-1),
                EffectiveTo = effectiveTo,
                Features = featureId.HasValue
                    ? [new CreatePlanVersionFeatureRequest(featureId.Value, true)]
                    : [],
                Quotas = quotaId.HasValue
                    ? [new CreatePlanVersionQuotaRequest(quotaId.Value, 100m)]
                    : []
            });

    private static Task<HttpResponseMessage> PostAsync<T>(
        HttpClient client,
        string route,
        T body) =>
        client.PostAsync(route, JsonContent.Create(body, options: JsonOptions));

    private static Task<HttpResponseMessage> PutAsync<T>(
        HttpClient client,
        string route,
        T body) =>
        client.PutAsync(route, JsonContent.Create(body, options: JsonOptions));

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(JsonOptions)
        ?? throw new InvalidOperationException("Response body was empty.");

    private static async Task<int> CountVersionsAsync(
        PlatformTenantWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        return await dbContext.PlanVersions.CountAsync();
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(
            namingPolicy: null,
            allowIntegerValues: false));
        return options;
    }
}
