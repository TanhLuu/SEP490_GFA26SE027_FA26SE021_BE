using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class TenantOperationsApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static readonly DateTimeOffset Now = new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Category", "Critical")]
    public async Task PurchasedPlanUsageLifecycleSupport_PreserveTenantHistoryAndScope()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(useRelationalDatabase: true);
        factory.Clock.SetUtcNow(Now);
        var applicantId = Guid.NewGuid();
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true, accountId: applicantId);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await CreateActiveTenantAsync(factory, applicant, admin, featureEnabled: true);
        using var tenantAdmin = factory.CreateAuthenticatedClient(
            accountId: applicantId, tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        using var wrongTenant = factory.CreateAuthenticatedClient(
            tenantId: Guid.NewGuid(), role: "ASSOCIATION_ADMIN");

        // Legacy rows remain readable as history, but cannot change purchased rights.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var legacyDb = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            legacyDb.Add(BizConnect.PlatformTenant.Domain.Entities.TenantFeatureOverride.Create(
                setup.TenantId, setup.FeatureId, false, "Historical restriction", Now, Now.AddDays(14), Guid.NewGuid(), Now));
            legacyDb.Add(BizConnect.PlatformTenant.Domain.Entities.TenantQuotaOverride.Create(
                setup.TenantId, setup.QuotaId, 200m, "Historical capacity", Now, Now.AddDays(14), Guid.NewGuid(), Now));
            await legacyDb.SaveChangesAsync();
        }
        foreach (var area in new[] { "feature-overrides", "quota-overrides" })
        {
            var route = $"/api/admin/tenants/{setup.TenantId}/{area}";
            using var read = await admin.GetAsync(route);
            using var create = await admin.PostAsJsonAsync(route, new { }, JsonOptions);
            using var expire = await admin.PostAsync($"{route}/{Guid.NewGuid()}/expire", null);
            Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, create.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, expire.StatusCode);
        }

        var entitlements = await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>(
            $"/api/tenants/{setup.TenantId}/entitlements", JsonOptions);
        var effectiveFeature = Assert.Single(entitlements!.Features);
        Assert.True(entitlements.TenantOperational);
        Assert.True(effectiveFeature.IsEnabled);
        Assert.Equal("PLAN", effectiveFeature.Source);
        Assert.Null(effectiveFeature.OverrideId);
        var quotas = await tenantAdmin.GetFromJsonAsync<EffectiveQuotasResponse>(
            $"/api/tenants/{setup.TenantId}/quotas", JsonOptions);
        Assert.Equal(100m, Assert.Single(quotas!.Quotas).LimitValue);
        Assert.Equal("PLAN", Assert.Single(quotas.Quotas).Source);
        Assert.Null(Assert.Single(quotas.Quotas).OverrideId);
        using var wrongTenantRead = await wrongTenant.GetAsync(
            $"/api/tenants/{setup.TenantId}/entitlements");
        Assert.Equal(HttpStatusCode.Forbidden, wrongTenantRead.StatusCode);

        await using (var usageScope = factory.Services.CreateAsyncScope())
        {
            await usageScope.ServiceProvider.GetRequiredService<ITenantUsageRecorder>().RecordAsync(
                new RecordTenantUsageSnapshot(
                    setup.TenantId, setup.QuotaId, 150m, Now.AddDays(-1), Now, Now),
                CancellationToken.None);
        }
        var usage = await tenantAdmin.GetFromJsonAsync<TenantUsageResponse[]>(
            $"/api/tenants/{setup.TenantId}/usage?quotaId={setup.QuotaId}", JsonOptions);
        Assert.Equal(150m, Assert.Single(usage!).PercentageUsed);

        var support = await PostCreatedAsync<SupportRequestResponse>(
            tenantAdmin,
            $"/api/tenants/{setup.TenantId}/support-requests",
            new CreateSupportRequest("TECHNICAL", "Need diagnostics", "Application is slow."));
        Assert.Empty(support.AccessGrants);
        var supportAccountId = Guid.NewGuid();
        var grant = await PostCreatedAsync<SupportAccessGrantResponse>(
            admin,
            $"/api/admin/support-requests/{support.SupportRequestId}/access-grants",
            new CreateSupportAccessGrantRequest(
                supportAccountId,
                SupportAccessScopes.TenantSupportDiagnostics,
                "Investigate the reported issue",
                Now.AddHours(2)));
        await using (var accessScope = factory.Services.CreateAsyncScope())
        {
            var access = accessScope.ServiceProvider.GetRequiredService<ISupportAccessService>();
            Assert.True(await access.IsSupportAccessGrantedAsync(
                supportAccountId, setup.TenantId, SupportAccessScopes.TenantSupportDiagnostics,
                Now.AddMinutes(1), CancellationToken.None));
        }
        _ = await PostOkAsync<SupportAccessGrantResponse>(
            admin,
            $"/api/admin/support-requests/{support.SupportRequestId}/access-grants/{grant.GrantId}/revoke");
        await using (var revokedScope = factory.Services.CreateAsyncScope())
        {
            Assert.False(await revokedScope.ServiceProvider.GetRequiredService<ISupportAccessService>()
                .IsSupportAccessGrantedAsync(
                    supportAccountId, setup.TenantId, SupportAccessScopes.TenantSupportDiagnostics,
                    Now.AddMinutes(2), CancellationToken.None));
        }

        Assert.Equal(TenantStatus.CLOSING, (await PostOkAsync<TenantLifecycleResponse>(
            admin, $"/api/admin/tenants/{setup.TenantId}/start-closing", new { })).Status);
        using var closingMutation = await tenantAdmin.PutAsJsonAsync(
            $"/api/tenants/{setup.TenantId}/profile",
            new UpdateTenantProfileRequest("Blocked", null, null, null, null, null, null), JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, closingMutation.StatusCode);
        var closingEntitlements = await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>(
            $"/api/tenants/{setup.TenantId}/entitlements", JsonOptions);
        Assert.False(closingEntitlements!.TenantOperational);

        var closed = await PostOkAsync<TenantLifecycleResponse>(
            admin, $"/api/admin/tenants/{setup.TenantId}/close",
            new { });
        Assert.Equal(TenantStatus.CLOSED, closed.Status);
        Assert.NotNull(closed.ClosedAt);
        var closedCurrent = await tenantAdmin.GetFromJsonAsync<SubscriptionResponse>(
            $"/api/tenants/{setup.TenantId}/subscriptions/current", JsonOptions);
        Assert.False(closedCurrent!.TenantOperational);
        Assert.False((await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>(
            $"/api/tenants/{setup.TenantId}/entitlements", JsonOptions))!.TenantOperational);

        var historicalUsage = await tenantAdmin.GetFromJsonAsync<TenantUsageResponse[]>(
            $"/api/tenants/{setup.TenantId}/usage", JsonOptions);
        Assert.Single(historicalUsage!);

        await using var verificationScope = factory.Services.CreateAsyncScope();
        var db = verificationScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(1, await db.TenantFeatureOverrides.CountAsync());
        Assert.Equal(1, await db.TenantQuotaOverrides.CountAsync());
        Assert.Equal(1, await db.TenantUsageSnapshots.CountAsync());
        Assert.Equal(1, await db.SupportRequests.CountAsync());
        Assert.Equal(1, await db.SupportAccessGrants.CountAsync());
    }

    [Fact]
    public async Task LegacyOverrides_CannotGrantUnpurchasedFeatureOrQuota()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(useRelationalDatabase: true);
        factory.Clock.SetUtcNow(Now);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await CreateActiveTenantAsync(factory, admin, admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var extraQuota = BizConnect.PlatformTenant.Domain.Entities.QuotaDefinition.Create(
            "LEGACY_QUOTA", "Historical quota", "items", null);
        db.Add(extraQuota);
        db.Add(BizConnect.PlatformTenant.Domain.Entities.TenantFeatureOverride.Create(
            setup.TenantId, setup.FeatureId, true, "Historical grant", Now, null, Guid.NewGuid(), Now));
        db.Add(BizConnect.PlatformTenant.Domain.Entities.TenantQuotaOverride.Create(
            setup.TenantId, setup.QuotaId, 0, "Historical restriction", Now, null, Guid.NewGuid(), Now));
        db.Add(BizConnect.PlatformTenant.Domain.Entities.TenantQuotaOverride.Create(
            setup.TenantId, extraQuota.QuotaId, 999, "Historical grant", Now, null, Guid.NewGuid(), Now));
        await db.SaveChangesAsync();

        var repository = scope.ServiceProvider.GetRequiredService<ITenantOperationsRepository>();
        var feature = Assert.Single((await repository.GetEffectiveFeaturesAsync(setup.TenantId, Now, default)).Features);
        Assert.False(feature.PlatformEnabled);
        Assert.False(feature.OperationalEnabled);
        Assert.Equal("PLAN", feature.Source);
        Assert.Null(feature.OverrideId);
        var quota = Assert.Single((await repository.GetEffectiveQuotasAsync(setup.TenantId, Now, default)).Quotas);
        Assert.Equal(setup.QuotaId, quota.QuotaId);
        Assert.Equal(100m, quota.LimitValue);
        Assert.Equal("PLAN", quota.Source);
        Assert.Null(quota.OverrideId);
        var policy = await scope.ServiceProvider.GetRequiredService<IQuotaPolicyReader>()
            .ReadAsync(setup.TenantId, "ACTIVE_MEMBERS", default);
        Assert.True(policy.Operational);
        Assert.Equal(100m, policy.LimitValue);
        var voting = await scope.ServiceProvider.GetRequiredService<IPackageCapabilityReader>()
            .ReadAsync(setup.TenantId, "VOTING", default);
        Assert.False(voting.IsEnabled);
    }

    internal static async Task<SetupResult> CreateActiveTenantAsync(
        PlatformTenantWebApplicationFactory factory,
        HttpClient applicant,
        HttpClient admin,
        bool featureEnabled = false)
    {
        var feature = await PostCreatedAsync<FeatureDefinitionResponse>(admin, "/api/admin/platform/features",
            new CreateFeatureDefinitionRequest("VOTING", "Voting", null, CatalogStatus.ACTIVE));
        var quota = await PostCreatedAsync<QuotaDefinitionResponse>(admin, "/api/admin/platform/quotas",
            new CreateQuotaDefinitionRequest("ACTIVE_MEMBERS", "Members", "hội viên", null));
        var plan = await PostCreatedAsync<PlatformPlanResponse>(admin, "/api/admin/platform/plans",
            new CreatePlatformPlanRequest("PHASE6_PLAN", "Phase 6 Plan", null, CatalogStatus.ACTIVE));
        var version = await PostCreatedAsync<PlanVersionResponse>(admin,
            $"/api/admin/platform/plans/{plan.PlanId}/versions",
            new CreatePlanVersionRequest
            {
                VersionNo = 1,
                PriceAmount = 100m,
                BillingPeriod = BillingPeriod.MONTHLY,
                EffectiveFrom = Now.AddDays(-1),
                Features = featureEnabled ? [new CreatePlanVersionFeatureRequest(feature.FeatureId)] : [],
                Quotas = [new CreatePlanVersionQuotaRequest(quota.QuotaId, 100m)]
            });
        var approved = await EstablishedAssociationSeed.CreateAsync(factory, applicant, version.PlanVersionId, "Operations Association");
        await using (var paymentScope = factory.Services.CreateAsyncScope())
        {
            await paymentScope.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>()
                .HandleAsync(new PlatformSubscriptionPaymentVerified(
                    Guid.NewGuid(), Guid.NewGuid(), approved.Tenant.TenantId,
                    approved.Subscription.SubscriptionId, Now, Now, "PHASE6-PAYMENT"),
                    CancellationToken.None);
        }
        await using (var dispatchScope = factory.Services.CreateAsyncScope())
        {
            await dispatchScope.ServiceProvider.GetRequiredService<IOutboxDispatcher>()
                .DispatchDueAsync(CancellationToken.None);
        }
        _ = await PostOkAsync<TenantActivationResult>(admin,
            $"/api/admin/tenants/{approved.Tenant.TenantId}/complete-provisioning");
        return new SetupResult(approved.Tenant.TenantId, feature.FeatureId, quota.QuotaId);
    }

    private static async Task<T> PostCreatedAsync<T>(HttpClient client, string route, object? body)
    {
        using var response = body is null
            ? await client.PostAsync(route, content: null)
            : await client.PostAsJsonAsync(route, body, JsonOptions);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<T>(response);
    }

    private static async Task<T> PostOkAsync<T>(HttpClient client, string route, object? body = null)
    {
        using var response = body is null
            ? await client.PostAsync(route, content: null)
            : await client.PostAsJsonAsync(route, body, JsonOptions);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<T>(response);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(JsonOptions)
        ?? throw new InvalidOperationException("Response body was empty.");

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(null, false));
        return options;
    }

    internal sealed record SetupResult(Guid TenantId, Guid FeatureId, Guid QuotaId);
}
