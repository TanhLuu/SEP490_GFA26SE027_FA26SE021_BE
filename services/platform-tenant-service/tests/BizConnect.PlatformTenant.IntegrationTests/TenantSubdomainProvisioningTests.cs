using System.Net;
using System.Net.Http.Json;
using BizConnect.PlatformTenant.Application.TenantSites;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class TenantSubdomainProvisioningTests
{
    [PostgreSqlFact]
    public async Task ApiRejectsAssignmentBeforeActivationAndPreservesVersionAndAuthorizationChecks()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(useRelationalDatabase: true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var business = factory.CreateAuthenticatedClient(role: "BUSINESS_OWNER");
        var id = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var tenant = Tenant.CreatePending(id, "SUBDOMAIN-GATE", "Test association", Guid.NewGuid(), now);
        db.Tenants.Add(tenant); await db.SaveChangesAsync();
        var path = $"/api/admin/tenants/{id}/site";
        var pending = await admin.GetFromJsonAsync<TenantSubdomainView>(path);
        Assert.False(pending!.CanManageSubdomain); Assert.Null(pending.SuggestedSubdomain);
        Assert.Equal(HttpStatusCode.Forbidden, (await business.PutAsJsonAsync(path, new { subdomain = "site-test", expectedVersion = tenant.Version })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(path, new { subdomain = "site-test", expectedVersion = tenant.Version })).StatusCode);
        tenant.StartProvisioning(now); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(path, new { subdomain = "site-test", expectedVersion = tenant.Version })).StatusCode);
        tenant.Activate(now); await db.SaveChangesAsync();
        var active = await admin.GetFromJsonAsync<TenantSubdomainView>(path);
        Assert.True(active!.CanManageSubdomain); Assert.NotNull(active.SuggestedSubdomain);
        var saved = await admin.PutAsJsonAsync(path, new { subdomain = "site-test", expectedVersion = active.Version });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("site-test", (await saved.Content.ReadFromJsonAsync<TenantSubdomainView>())!.Subdomain);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(path, new { subdomain = "another-site", expectedVersion = active.Version })).StatusCode);
        await db.Entry(tenant).ReloadAsync();
        tenant.Suspend(Guid.NewGuid(), "Test suspension", now); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(path, new { subdomain = "another-site", expectedVersion = tenant.Version })).StatusCode);
        Assert.Equal("site-test", (await admin.GetFromJsonAsync<TenantSubdomainView>(path))!.Subdomain);
    }
}
