using System.Net;
using System.Net.Http.Json;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class AssociationRegistrationApiTests
{
    [PostgreSqlFact]
    public async Task Assigned_administrator_discovery_remains_owned_and_admin_list_filters_tenant_state()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var now = factory.Clock.GetUtcNow();
        var registration = AssociationRegistration.CreatePendingAssignment(ownerId, "Managed Association", null,
            "contact@example.test", null, null, "Administrator", "owner@example.test", null, now);
        registration.EstablishBySuperAdmin(tenantId, Guid.NewGuid(), now);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            db.AddRange(registration, Tenant.CreatePending(tenantId, "TEN-TEST", "Managed Association", Guid.NewGuid(), now));
            await db.SaveChangesAsync();
        }
        using var owner = factory.CreateAuthenticatedClient(accountId: ownerId);
        using var other = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var mine = await owner.GetAsync("/api/association-registrations/mine/page?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Contains(registration.AssociationRegistrationId.ToString(), await mine.Content.ReadAsStringAsync());
        using var owned = await owner.GetAsync($"/api/association-registrations/{registration.AssociationRegistrationId}");
        using var denied = await other.GetAsync($"/api/association-registrations/{registration.AssociationRegistrationId}");
        Assert.Equal(HttpStatusCode.OK, owned.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var pending = await admin.GetAsync("/api/admin/tenants?status=PENDING&page=1&pageSize=20");
        using var active = await admin.GetAsync("/api/admin/tenants?status=ACTIVE&page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, pending.StatusCode);
        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        using var pendingBody = System.Text.Json.JsonDocument.Parse(await pending.Content.ReadAsStringAsync());
        using var activeBody = System.Text.Json.JsonDocument.Parse(await active.Content.ReadAsStringAsync());
        Assert.Equal(1, pendingBody.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, activeBody.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(tenantId, pendingBody.RootElement.GetProperty("items")[0].GetProperty("tenantId").GetGuid());
    }

    [Fact]
    public async Task Retired_registration_review_and_self_submission_routes_are_not_exposed_even_to_super_admin()
    {
        await using var factory = new PlatformTenantWebApplicationFactory();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var id = Guid.NewGuid();
        foreach (var route in new[] { "/api/admin/association-registrations", $"/api/admin/association-registrations/{id}" })
        {
            using var response = await admin.GetAsync(route);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        foreach (var route in new[] {
            $"/api/admin/association-registrations/{id}/start-review",
            $"/api/admin/association-registrations/{id}/request-information",
            $"/api/admin/association-registrations/{id}/reject",
            $"/api/admin/association-registrations/{id}/approve",
            $"/api/association-registrations/{id}/submit",
            $"/api/association-registrations/{id}/withdraw" })
        {
            using var response = await admin.PostAsync(route, null);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        using var create = await admin.PostAsync("/api/association-registrations", null);
        Assert.Equal(HttpStatusCode.NotFound, create.StatusCode);
    }
}
