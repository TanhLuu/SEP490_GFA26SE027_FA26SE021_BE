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
    public async Task OverridesUsageLifecycleSupportAndExport_PreserveTenantHistoryAndScope()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(useRelationalDatabase: true);
        factory.Clock.SetUtcNow(Now);
        var applicantId = Guid.NewGuid();
        using var applicant = factory.CreateAuthenticatedClient(accountId: applicantId);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await CreateActiveTenantAsync(factory, applicant, admin);
        using var tenantAdmin = factory.CreateAuthenticatedClient(
            accountId: applicantId, tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        using var wrongTenant = factory.CreateAuthenticatedClient(
            tenantId: Guid.NewGuid(), role: "ASSOCIATION_ADMIN");

        var featureOverride = await PostCreatedAsync<TenantFeatureOverrideResponse>(
            admin,
            $"/api/admin/tenants/{setup.TenantId}/feature-overrides",
            new CreateFeatureOverrideRequest(
                setup.FeatureId, true, "Controlled trial", Now, Now.AddDays(14)));
        var quotaOverride = await PostCreatedAsync<TenantQuotaOverrideResponse>(
            admin,
            $"/api/admin/tenants/{setup.TenantId}/quota-overrides",
            new CreateQuotaOverrideRequest(
                setup.QuotaId, 200m, "Temporary capacity", Now, Now.AddDays(14)));
        Assert.True(featureOverride.IsEnabled);
        Assert.Equal(200m, quotaOverride.LimitValue);

        using var overlapping = await admin.PostAsJsonAsync(
            $"/api/admin/tenants/{setup.TenantId}/feature-overrides",
            new CreateFeatureOverrideRequest(
                setup.FeatureId, false, "Overlap", Now.AddDays(1), Now.AddDays(2)),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, overlapping.StatusCode);

        var entitlements = await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>(
            $"/api/tenants/{setup.TenantId}/entitlements", JsonOptions);
        var effectiveFeature = Assert.Single(entitlements!.Features);
        Assert.True(entitlements.TenantOperational);
        Assert.True(effectiveFeature.IsEnabled);
        Assert.Equal("OVERRIDE", effectiveFeature.Source);
        var quotas = await tenantAdmin.GetFromJsonAsync<EffectiveQuotasResponse>(
            $"/api/tenants/{setup.TenantId}/quotas", JsonOptions);
        Assert.Equal(200m, Assert.Single(quotas!.Quotas).LimitValue);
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
        Assert.Equal(75m, Assert.Single(usage!).PercentageUsed);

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

        Assert.Equal(TenantStatus.SUSPENDED, (await PostOkAsync<TenantLifecycleResponse>(
            admin, $"/api/admin/tenants/{setup.TenantId}/suspend",
            new TenantLifecycleRequest("Compliance review"))).Status);
        using var suspendedMutation = await tenantAdmin.PutAsJsonAsync(
            $"/api/tenants/{setup.TenantId}/profile",
            new UpdateTenantProfileRequest("Blocked", null, null, null, null, null, null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, suspendedMutation.StatusCode);
        var suspendedEntitlements = await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>(
            $"/api/tenants/{setup.TenantId}/entitlements", JsonOptions);
        Assert.False(suspendedEntitlements!.TenantOperational);
        Assert.Equal(TenantStatus.ACTIVE, (await PostOkAsync<TenantLifecycleResponse>(
            admin, $"/api/admin/tenants/{setup.TenantId}/reactivate",
            new TenantLifecycleRequest("Review completed"))).Status);
        Assert.Equal(TenantStatus.CLOSING, (await PostOkAsync<TenantLifecycleResponse>(
            admin, $"/api/admin/tenants/{setup.TenantId}/start-closing",
            new TenantLifecycleRequest("Tenant requested closure"))).Status);

        var export = await PostCreatedAsync<TenantExportPackageResponse>(
            tenantAdmin,
            $"/api/tenants/{setup.TenantId}/exports",
            body: null);
        using var requestedExportClose = await admin.PostAsJsonAsync(
            $"/api/admin/tenants/{setup.TenantId}/close",
            new TenantLifecycleRequest("Decommission complete"), JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, requestedExportClose.StatusCode);
        await using (var exportScope = factory.Services.CreateAsyncScope())
        {
            await exportScope.ServiceProvider.GetRequiredService<ITenantExportProcessor>()
                .StartAsync(export.ExportPackageId, CancellationToken.None);
        }
        using var blockedClose = await admin.PostAsJsonAsync(
            $"/api/admin/tenants/{setup.TenantId}/close",
            new TenantLifecycleRequest("Decommission complete"), JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, blockedClose.StatusCode);
        await using (var exportScope = factory.Services.CreateAsyncScope())
        {
            await exportScope.ServiceProvider.GetRequiredService<ITenantExportProcessor>()
                .CompleteAsync(
                    export.ExportPackageId,
                    new CompleteTenantExportPackage(
                        $"tenant-exports/{setup.TenantId}/{export.ExportPackageId}.zip",
                        new string('a', 64),
                        25,
                        Now.AddMinutes(10),
                        Now.AddDays(7)),
                    CancellationToken.None);
        }
        var closed = await PostOkAsync<TenantLifecycleResponse>(
            admin, $"/api/admin/tenants/{setup.TenantId}/close",
            new TenantLifecycleRequest("Decommission complete"));
        Assert.Equal(TenantStatus.CLOSED, closed.Status);
        Assert.NotNull(closed.ClosedAt);
        var closedCurrent = await tenantAdmin.GetFromJsonAsync<SubscriptionResponse>(
            $"/api/tenants/{setup.TenantId}/subscriptions/current", JsonOptions);
        Assert.False(closedCurrent!.TenantOperational);
        Assert.False((await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>(
            $"/api/tenants/{setup.TenantId}/entitlements", JsonOptions))!.TenantOperational);

        using var closedOverride = await admin.PostAsJsonAsync(
            $"/api/admin/tenants/{setup.TenantId}/quota-overrides",
            new CreateQuotaOverrideRequest(
                setup.QuotaId, 300m, "Not allowed", Now.AddDays(1), null), JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, closedOverride.StatusCode);
        using var closedExport = await tenantAdmin.PostAsync(
            $"/api/tenants/{setup.TenantId}/exports", content: null);
        Assert.Equal(HttpStatusCode.Conflict, closedExport.StatusCode);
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
        Assert.Equal(1, await db.TenantExportPackages.CountAsync());
    }

    internal static async Task<SetupResult> CreateActiveTenantAsync(
        PlatformTenantWebApplicationFactory factory,
        HttpClient applicant,
        HttpClient admin,
        bool featureEnabled = false)
    {
        var feature = await PostCreatedAsync<FeatureDefinitionResponse>(admin, "/api/admin/platform/features",
            new CreateFeatureDefinitionRequest("PHASE6_FEATURE", "Phase 6 Feature", null, CatalogStatus.ACTIVE));
        var quota = await PostCreatedAsync<QuotaDefinitionResponse>(admin, "/api/admin/platform/quotas",
            new CreateQuotaDefinitionRequest("PHASE6_QUOTA", "Phase 6 Quota", "items", null));
        var plan = await PostCreatedAsync<PlatformPlanResponse>(admin, "/api/admin/platform/plans",
            new CreatePlatformPlanRequest("PHASE6_PLAN", "Phase 6 Plan", null, CatalogStatus.ACTIVE));
        var version = await PostCreatedAsync<PlanVersionResponse>(admin,
            $"/api/admin/platform/plans/{plan.PlanId}/versions",
            new CreatePlanVersionRequest
            {
                VersionNo = 1,
                PriceAmount = 100m,
                Currency = "VND",
                BillingPeriod = BillingPeriod.MONTHLY,
                EffectiveFrom = Now.AddDays(-1),
                Features = [new CreatePlanVersionFeatureRequest(feature.FeatureId, featureEnabled)],
                Quotas = [new CreatePlanVersionQuotaRequest(quota.QuotaId, 100m)]
            });
        var registration = await PostCreatedAsync<AssociationRegistrationResponse>(applicant,
            "/api/association-registrations",
            new CreateAssociationRegistrationRequest(
                "Phase 6 Association", "PHASE6", "contact@example.com", null, null,
                "Representative", "representative@example.com", version.PlanVersionId));
        _ = await PostOkAsync<AssociationRegistrationResponse>(applicant,
            $"/api/association-registrations/{registration.AssociationRegistrationId}/submit");
        _ = await PostOkAsync<AssociationRegistrationResponse>(admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/start-review");
        var approved = await PostOkAsync<AssociationRegistrationApprovalResponse>(admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/approve");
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
