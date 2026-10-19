using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class AssociationColorsTests
{
    private static readonly DateTimeOffset Now = new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero);

    [PostgreSqlFact]
    public async Task Business_can_read_only_active_association_colors_without_private_branding_access()
    {

        await using var factory = new PlatformTenantWebApplicationFactory(useRelationalDatabase: true);
        using var business = factory.CreateAuthenticatedClient(role: "BUSINESS_OWNER");
        var active = Guid.NewGuid();
        var pending = Guid.NewGuid();
        var unbranded = Guid.NewGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var association = CreateTenant(active, true);
            association.ChangeSubdomain("hoabinh", Now);
            db.Tenants.AddRange(association, CreateTenant(pending, false), CreateTenant(unbranded, true));
            db.TenantProfiles.AddRange(new[] { active, pending, unbranded }
                .Select(id => TenantProfile.CreateInitial(id, "Colors association", null, null, null, null, Now)));
            db.TenantBranding.Add(TenantBranding.Create(active, "private-logo-key", "private-favicon-key", "#123456", "#abcdef", Now));
            await db.SaveChangesAsync();
        }
        using var response = await business.GetAsync($"/api/associations/{active}/colors");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "displayName", "primaryColor", "secondaryColor", "subdomain", "tenantId" },
            json.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.Equal("hoabinh", json.RootElement.GetProperty("subdomain").GetString());
        Assert.Equal("Colors association", json.RootElement.GetProperty("displayName").GetString());
        Assert.Equal("#123456", json.RootElement.GetProperty("primaryColor").GetString());
        using var defaults = JsonDocument.Parse(await business.GetStringAsync($"/api/associations/{unbranded}/colors"));
        Assert.Equal(JsonValueKind.Null, defaults.RootElement.GetProperty("primaryColor").ValueKind);
        Assert.Equal(JsonValueKind.Null, defaults.RootElement.GetProperty("subdomain").ValueKind);
        using var staff = factory.CreateAuthenticatedClient(tenantId: active, role: "EVENT_READER",
            permissions: ["COMMUNITY_EVENT_READ"]);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync($"/api/associations/{active}/colors")).StatusCode);
        foreach (var id in new[] { pending, Guid.NewGuid() })
            Assert.Equal(HttpStatusCode.NotFound, (await business.GetAsync($"/api/associations/{id}/colors")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await business.GetAsync($"/api/tenants/{active}/branding")).StatusCode);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/associations/{active}/colors")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task Branding_validates_colors_preserves_authorization_and_can_restore_default_colors()
    {

        await using var factory = new PlatformTenantWebApplicationFactory(useRelationalDatabase: true);
        factory.Clock.SetUtcNow(Now);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(factory, admin, admin);
        using var owner = factory.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        using var other = factory.CreateAuthenticatedClient(tenantId: Guid.NewGuid(), role: "ASSOCIATION_ADMIN");
        var path = $"/api/tenants/{setup.TenantId}/branding";
        var expectedUpdatedAt = (await owner.GetFromJsonAsync<BizConnect.PlatformTenant.Application.Tenants.TenantBrandingResponse>(path))!.UpdatedAt;
        var valid = new { expectedUpdatedAt, logoObjectKey = "keep-logo", faviconObjectKey = (string?)null, primaryColor = " #123456 ", secondaryColor = "#abcdef" };
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsJsonAsync(path, valid)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(path, valid)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(path, valid)).StatusCode);
        foreach (var invalid in new[] { "red", "#fff", "#gg1234", "url(script)" })
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path,
                new { primaryColor = invalid, secondaryColor = "#abcdef" })).StatusCode);
        using var persisted = JsonDocument.Parse(await owner.GetStringAsync(path));
        Assert.Equal("#123456", persisted.RootElement.GetProperty("primaryColor").GetString());
        Assert.Equal("keep-logo", persisted.RootElement.GetProperty("logoObjectKey").GetString());
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(path,
            new { expectedUpdatedAt = persisted.RootElement.GetProperty("updatedAt").GetString(), logoObjectKey = "keep-logo", primaryColor = "", secondaryColor = (string?)null })).StatusCode);
        using var cleared = JsonDocument.Parse(await owner.GetStringAsync($"/api/associations/{setup.TenantId}/colors"));
        Assert.Equal(JsonValueKind.Null, cleared.RootElement.GetProperty("primaryColor").ValueKind);
    }

    [PostgreSqlFact]
    public async Task Removed_export_routes_and_storage_are_unavailable_and_closed_colors_are_not_exposed()
    {

        await using var factory = new PlatformTenantWebApplicationFactory(useRelationalDatabase: true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var id = Guid.NewGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var tenant = CreateTenant(id, true);
            tenant.StartClosing(Guid.NewGuid(), Now);
            tenant.Close(Guid.NewGuid(), Now);
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
            Assert.DoesNotContain(db.Model.GetEntityTypes(), t => t.ClrType.Name == "TenantExportPackage");
        }
        var path = $"/api/tenants/{id}/exports";
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{path}/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/associations/{id}/colors")).StatusCode);
    }

    private static Tenant CreateTenant(Guid id, bool active)
    {
        var tenant = Tenant.CreatePending(id, id.ToString("N"), "Colors association", Guid.NewGuid(), Now);
        if (active) { tenant.StartProvisioning(Now); tenant.Activate(Now); }
        return tenant;
    }
}
