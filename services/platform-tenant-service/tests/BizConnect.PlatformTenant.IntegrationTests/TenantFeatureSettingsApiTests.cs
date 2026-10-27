using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class TenantFeatureSettingsApiTests
{
    private static readonly DateTimeOffset Now = new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private const string Code = "VOTING";

    [PostgreSqlFact]
    [Trait("Category", "Critical")]
    public async Task PreferenceToggle_IsLazyAndDoesNotChangePlatformEntitlement()
    {
        await using var factory = Factory();
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(factory, applicant, admin, true);
        using var tenantAdmin = factory.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        var route = $"/api/tenants/{setup.TenantId}";
        DateTimeOffset profileStamp, brandingStamp;
        await using (var stampScope = factory.Services.CreateAsyncScope())
        {
            var stampDb = stampScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            profileStamp = await stampDb.TenantProfiles.Where(p => p.TenantId == setup.TenantId).Select(p => p.UpdatedAt).SingleAsync();
            brandingStamp = await stampDb.TenantBranding.Where(p => p.TenantId == setup.TenantId).Select(p => (DateTimeOffset?)p.UpdatedAt).SingleOrDefaultAsync() ?? DateTimeOffset.MinValue;
        }
        var initial = await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>($"{route}/feature-settings", JsonOptions);
        Assert.True(Assert.Single(initial!.Features, f => f.Code == "VOTING").OperationalEnabled);
        Assert.True(Assert.Single(initial.Features, f => f.Code == "VOTING").TenantEnabled);
        await using (var scope = factory.Services.CreateAsyncScope())
            Assert.Empty(await scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>().TenantSettings.ToArrayAsync());

        foreach (var enabled in new[] { false, true })
        {
            using var update = await tenantAdmin.PutAsJsonAsync($"{route}/feature-settings/{Code}", new { enabled });
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
            var feature = (await update.Content.ReadFromJsonAsync<EffectiveFeatureResponse>(JsonOptions))!;
            Assert.True(feature.PlatformEnabled);
            Assert.True(feature.IsEnabled);
            Assert.Equal(enabled, feature.TenantEnabled);
            Assert.Equal(enabled, feature.OperationalEnabled);
            var read = await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>($"{route}/entitlements", JsonOptions);
            Assert.Equal(enabled, Assert.Single(read!.Features, f => f.Code == "VOTING").OperationalEnabled);
        }
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var setting = Assert.Single(await db.TenantSettings.ToArrayAsync());
            Assert.Equal($"feature.{Code}.enabled", setting.SettingKey);
            Assert.True(setting.IsEnabled);
            Assert.Equal((await db.FeatureDefinitions.SingleAsync(f => f.Code == "VOTING")).FeatureId,
                (await db.PlanVersionFeatures.SingleAsync(f => f.FeatureId == setup.FeatureId)).FeatureId);
            Assert.Single(await db.PlanVersions.ToArrayAsync());
        }
        using var closing = await admin.PostAsJsonAsync($"/api/admin/tenants/{setup.TenantId}/start-closing", new { });
        Assert.Equal(HttpStatusCode.OK, closing.StatusCode);
        var closingEntitlements = await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>($"{route}/feature-settings", JsonOptions);
        Assert.False(Assert.Single(closingEntitlements!.Features, f => f.Code == "VOTING").OperationalEnabled);
        Assert.True(Assert.Single(closingEntitlements.Features, f => f.Code == "VOTING").PlatformEnabled);
        using var blocked = await tenantAdmin.PutAsJsonAsync($"{route}/feature-settings/{Code}", new { enabled = false });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
    }

    [PostgreSqlTheory]
    [InlineData(true, true, HttpStatusCode.OK)]
    [InlineData(false, true, HttpStatusCode.Forbidden)]
    [InlineData(true, false, HttpStatusCode.Forbidden)]
    [Trait("Category", "Critical")]
    public async Task CustomStaff_MustHavePermissionAndMatchingTrustedScope(bool permission, bool correctTenant, HttpStatusCode expected)
    {
        await using var factory = Factory();
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(factory, applicant, admin, true);
        using var staff = factory.CreateAuthenticatedClient(tenantId: correctTenant ? setup.TenantId : Guid.NewGuid(), role: "CUSTOM_STAFF",
            permissions: permission ? [TenantPermissions.FeatureConfigure] : []);
        // A body TenantId cannot replace the signed tenant claim.
        using var response = await staff.PutAsJsonAsync($"/api/tenants/{setup.TenantId}/feature-settings/{Code}",
            new { enabled = false, tenantId = setup.TenantId });
        Assert.Equal(expected, response.StatusCode);
        using var read = await staff.GetAsync($"/api/tenants/{setup.TenantId}/feature-settings");
        Assert.Equal(expected, read.StatusCode);
        using var platformOverride = await staff.PostAsJsonAsync($"/api/admin/tenants/{setup.TenantId}/feature-overrides",
            new { featureId = setup.FeatureId, isEnabled = true }, JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, platformOverride.StatusCode);
    }

    [PostgreSqlFact]
    [Trait("Category", "Critical")]
    public async Task ExistingMutations_RequireTheirOwnPermission_NotReadPermission()
    {
        await using var factory = Factory();
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(factory, applicant, admin, true);
        Guid planVersionId, subscriptionId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            planVersionId = (await scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>().PlanVersions.SingleAsync()).PlanVersionId;
            subscriptionId = (await scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>().TenantSubscriptions.SingleAsync()).SubscriptionId;
        }
        var route = $"/api/tenants/{setup.TenantId}";
        DateTimeOffset profileStamp, brandingStamp;
        await using (var stampScope = factory.Services.CreateAsyncScope())
        {
            var stampDb = stampScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            profileStamp = await stampDb.TenantProfiles.Where(p => p.TenantId == setup.TenantId).Select(p => p.UpdatedAt).SingleAsync();
            brandingStamp = await stampDb.TenantBranding.Where(p => p.TenantId == setup.TenantId).Select(p => (DateTimeOffset?)p.UpdatedAt).SingleOrDefaultAsync() ?? DateTimeOffset.MinValue;
        }
        (HttpMethod Method, string Path, object? Body, string Permission, HttpStatusCode Expected)[] operations =
        [
            (HttpMethod.Put, "profile", new UpdateTenantProfileRequest("Updated", profileStamp),
                TenantPermissions.ProfileUpdate, HttpStatusCode.OK),
            (HttpMethod.Put, "branding", new UpdateTenantBrandingRequest(null, null, "#112233", "#445566", brandingStamp),
                TenantPermissions.BrandingUpdate, HttpStatusCode.OK),
            (HttpMethod.Post, "support-requests", new { category = "PLATFORM_TECHNICAL", subject = "Help", description = "Details" },
                TenantPermissions.SupportCreate, HttpStatusCode.Created),
            (HttpMethod.Post, "subscriptions/renew", new RenewSubscriptionRequest(planVersionId, subscriptionId),
                TenantPermissions.SubscriptionManage, HttpStatusCode.Created)
        ];
        using var reader = factory.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "CUSTOM_STAFF",
            permissions: [TenantPermissions.ProfileRead, TenantPermissions.BrandingRead,
                TenantPermissions.SupportRead, TenantPermissions.SubscriptionRead]);
        foreach (var operation in operations)
        {
            using var deniedRequest = new HttpRequestMessage(operation.Method, $"{route}/{operation.Path}")
            {
                Content = operation.Body is null ? null : JsonContent.Create(operation.Body, options: JsonOptions)
            };
            using var denied = await reader.SendAsync(deniedRequest);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            using var writer = factory.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "CUSTOM_STAFF", permissions: [operation.Permission]);
            using var allowedRequest = new HttpRequestMessage(operation.Method, $"{route}/{operation.Path}")
            {
                Content = operation.Body is null ? null : JsonContent.Create(operation.Body, options: JsonOptions)
            };
            using var allowed = await writer.SendAsync(allowedRequest);
            Assert.True(allowed.StatusCode == operation.Expected, await allowed.Content.ReadAsStringAsync());
        }
    }

    private static PlatformTenantWebApplicationFactory Factory()
    {
        var factory = new PlatformTenantWebApplicationFactory(true);
        factory.Clock.SetUtcNow(Now);
        return factory;
    }
}
