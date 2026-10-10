using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class TenantFeatureSettingsApiTests
{
    private static readonly DateTimeOffset Now = new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private const string Code = "VOTING";

    [Fact]
    [Trait("Category", "Critical")]
    public async Task PreferenceToggle_IsLazyAndDoesNotChangePlatformEntitlement()
    {
        await using var factory = Factory();
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(factory, applicant, admin, true);
        using var tenantAdmin = factory.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        var route = $"/api/tenants/{setup.TenantId}";
        var initial = await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>($"{route}/feature-settings", JsonOptions);
        Assert.True(Assert.Single(initial!.Features).OperationalEnabled);
        Assert.True(Assert.Single(initial.Features).TenantEnabled);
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
            Assert.Equal(enabled, Assert.Single(read!.Features).OperationalEnabled);
        }
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var setting = Assert.Single(await db.TenantSettings.ToArrayAsync());
            Assert.Equal($"feature.{Code}.enabled", setting.SettingKey);
            Assert.Equal(TenantSettingValueType.BOOLEAN, setting.ValueType);
            Assert.Equal("true", setting.SettingValue);
            Assert.Equal((await db.FeatureDefinitions.SingleAsync()).FeatureId,
                (await db.PlanVersionFeatures.SingleAsync()).FeatureId);
            Assert.Empty(await db.TenantFeatureOverrides.ToArrayAsync());
            Assert.Single(await db.PlanVersions.ToArrayAsync());
        }
        using var suspend = await admin.PostAsJsonAsync($"/api/admin/tenants/{setup.TenantId}/suspend", new { reason = "Review" });
        Assert.Equal(HttpStatusCode.OK, suspend.StatusCode);
        var suspended = await tenantAdmin.GetFromJsonAsync<EffectiveEntitlementsResponse>($"{route}/feature-settings", JsonOptions);
        Assert.False(Assert.Single(suspended!.Features).OperationalEnabled);
        Assert.True(Assert.Single(suspended.Features).PlatformEnabled);
        using var blocked = await tenantAdmin.PutAsJsonAsync($"{route}/feature-settings/{Code}", new { enabled = false });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
    }

    [Theory]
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
            new CreateFeatureOverrideRequest(setup.FeatureId, true, "Not permitted", Now, null), JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, platformOverride.StatusCode);
    }

    [Fact]
    [Trait("Category", "Critical")]
    public async Task ExistingMutations_RequireTheirOwnPermission_NotReadPermission()
    {
        await using var factory = Factory();
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(factory, applicant, admin, true);
        Guid planVersionId;
        await using (var scope = factory.Services.CreateAsyncScope())
            planVersionId = (await scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>().PlanVersions.SingleAsync()).PlanVersionId;
        var route = $"/api/tenants/{setup.TenantId}";
        (HttpMethod Method, string Path, object? Body, string Permission, HttpStatusCode Expected)[] operations =
        [
            (HttpMethod.Put, "profile", new UpdateTenantProfileRequest("Updated", null, null, null, null, null, null),
                TenantPermissions.ProfileUpdate, HttpStatusCode.OK),
            (HttpMethod.Put, "branding", new UpdateTenantBrandingRequest(null, null, "#112233", "#445566"),
                TenantPermissions.BrandingUpdate, HttpStatusCode.OK),
            (HttpMethod.Put, "settings/notifications.enabled", new UpsertTenantSettingRequest("true", TenantSettingValueType.BOOLEAN),
                TenantPermissions.SettingUpdate, HttpStatusCode.OK),
            (HttpMethod.Post, "support-requests", new { category = "TECHNICAL", subject = "Help", description = "Details" },
                TenantPermissions.SupportCreate, HttpStatusCode.Created),
            (HttpMethod.Post, "exports", null, TenantPermissions.ExportRequest, HttpStatusCode.Created),
            (HttpMethod.Post, "subscriptions/renew", new RenewSubscriptionRequest(planVersionId),
                TenantPermissions.SubscriptionManage, HttpStatusCode.Created)
        ];
        using var reader = factory.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "CUSTOM_STAFF",
            permissions: [TenantPermissions.ProfileRead, TenantPermissions.BrandingRead, TenantPermissions.SettingRead,
                TenantPermissions.SupportRead, TenantPermissions.ExportRead, TenantPermissions.SubscriptionRead]);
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
