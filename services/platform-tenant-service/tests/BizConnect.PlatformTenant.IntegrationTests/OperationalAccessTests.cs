using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class OperationalAccessTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static async Task<(Guid Tenant, Guid Subscription, Guid PlanVersion)> Activate(PlatformTenantWebApplicationFactory factory)
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2027, 8, 1, 9, 0, 0, TimeSpan.Zero));
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        var approved = await TenantActivationApiTests.CreateApprovedTenantAsync(factory, applicant, admin);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default);
        await scope.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>().HandleAsync(new(Guid.NewGuid(), Guid.NewGuid(),
            approved.Tenant.TenantId, approved.Subscription.SubscriptionId, factory.Clock.GetUtcNow(), factory.Clock.GetUtcNow(), null), default);
        await scope.ServiceProvider.GetRequiredService<ITenantProvisioningService>().CompleteAsync(approved.Tenant.TenantId, default);
        return (approved.Tenant.TenantId, approved.Subscription.SubscriptionId, approved.Subscription.PlanVersionId);
    }
    [PostgreSqlFact]
    public async Task Expiry_blocks_workspace_at_boundary_but_preserves_history_support_and_paid_renewal_recovery()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var active = await Activate(factory);
        using var tenant = factory.CreateAuthenticatedClient(tenantId: active.Tenant, role: "ASSOCIATION_ADMIN");
        DateTimeOffset ends;
        await using (var scope = factory.Services.CreateAsyncScope())
            ends = await scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>().TenantSubscriptions
                .Where(s => s.SubscriptionId == active.Subscription).Select(s => s.EndsAt).SingleAsync();
        factory.Clock.SetUtcNow(ends.AddTicks(-1));
        Assert.Equal(HttpStatusCode.OK, (await tenant.GetAsync($"/api/tenants/{active.Tenant}/profile")).StatusCode);
        factory.Clock.SetUtcNow(ends);
        foreach (var path in new[] { "profile", "branding" })
            Assert.Equal(HttpStatusCode.Forbidden, (await tenant.GetAsync($"/api/tenants/{active.Tenant}/{path}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.GetAsync($"/api/tenants/{active.Tenant}/feature-settings")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tenant.GetAsync($"/api/tenants/{active.Tenant}/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tenant.PutAsJsonAsync($"/api/tenants/{active.Tenant}/profile",
            new UpdateTenantProfileRequest("Expired attempt", null, null, null, null, null), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tenant.GetAsync($"/api/tenants/{active.Tenant}/subscriptions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tenant.GetAsync($"/api/tenants/{active.Tenant}/support-requests/page")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tenant.PostAsync($"/api/tenants/{active.Tenant}/exports", null)).StatusCode);
        var renewed = await tenant.PostAsJsonAsync($"/api/tenants/{active.Tenant}/subscriptions/renew", new { targetPlanVersionId = active.PlanVersion });
        Assert.True(renewed.StatusCode == HttpStatusCode.Created, await renewed.Content.ReadAsStringAsync());
        var term = (await renewed.Content.ReadFromJsonAsync<SubscriptionChangeResponse>(Json))!.Subscription;
        Assert.Equal(ends, term.StartsAt);
        await using var verification = factory.Services.CreateAsyncScope();
        var db = verification.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(TenantStatus.ACTIVE, (await db.Tenants.SingleAsync(t => t.TenantId == active.Tenant)).Status);
        await verification.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>().HandleAsync(new(Guid.NewGuid(), Guid.NewGuid(),
            active.Tenant, term.SubscriptionId, ends, ends, null), default);
        await verification.ServiceProvider.GetRequiredService<ISubscriptionTermTransitionService>().TransitionDueAsync(20, default);
        Assert.Equal(HttpStatusCode.OK, (await tenant.GetAsync($"/api/tenants/{active.Tenant}/profile")).StatusCode);
        Assert.Equal(2, await db.TenantSubscriptions.CountAsync(s => s.TenantId == active.Tenant));
    }
    [PostgreSqlFact]
    public async Task Closing_denies_workspace_immediately_and_lifecycle_commands_are_versioned_without_duplicate_history()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var active = await Activate(factory);
        using var tenant = factory.CreateAuthenticatedClient(tenantId: active.Tenant, role: "ASSOCIATION_ADMIN");
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        foreach (var action in new[] { "start-closing", "start-closing" })
            Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/admin/tenants/{active.Tenant}/{action}", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.GetAsync($"/api/tenants/{active.Tenant}/profile")).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var revoked = Assert.Single(await db.OutboxMessages.Where(m => m.EventType == IntegrationEventTypes.AssociationAdminAccessRevocationRequested).ToArrayAsync());
        var fence = JsonSerializer.Deserialize<AssociationAdminAccessCommand>(revoked.Payload, Json)!;
        Assert.Equal((await db.Tenants.AsNoTracking().SingleAsync(t => t.TenantId == active.Tenant)).Version, fence.LifecycleVersion);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/admin/tenants/{active.Tenant}/reactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/tenants/{active.Tenant}/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/admin/tenants/{active.Tenant}/reactivate", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tenant.GetAsync($"/api/tenants/{active.Tenant}/profile")).StatusCode);
        Assert.Equal(2, await db.OutboxMessages.CountAsync(m => m.EventType == IntegrationEventTypes.AssociationAdminAccessActivationRequested));
        Assert.Equal(6, await db.TenantStatusHistory.CountAsync(h => h.TenantId == active.Tenant));
    }
    [Fact]
    public async Task Mutable_signed_claims_headers_and_revoked_sessions_cannot_replace_live_IAM_authority()
    {
        await using var factory = new PlatformTenantWebApplicationFactory();
        var tenant = Guid.NewGuid();
        using var applicant = factory.CreateAuthenticatedClient(extraClaims: [new Claim("role", "SUPER_ADMIN"), new Claim("tenant_id", tenant.ToString()),
            new Claim("permission", TenantPermissions.ProfileRead), new Claim("platform:verified_role", "SUPER_ADMIN")]);
        using var strippedAdmin = factory.CreateAuthenticatedClient(tenantId: tenant, role: "ASSOCIATION_ADMIN", permissions: []);
        Assert.Equal(HttpStatusCode.Forbidden, (await strippedAdmin.GetAsync($"/api/tenants/{tenant}/profile")).StatusCode);
        applicant.DefaultRequestHeaders.Add("X-Role", "SUPER_ADMIN");
        applicant.DefaultRequestHeaders.Add("X-Tenant-Id", tenant.ToString());
        Assert.Equal(HttpStatusCode.OK, (await applicant.GetAsync("/api/system/info")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await applicant.GetAsync("/api/admin/platform/plans")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await applicant.GetAsync($"/api/tenants/{tenant}/profile")).StatusCode);
        factory.IamUnavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await applicant.GetAsync("/api/system/info")).StatusCode);
        factory.IamUnavailable = false;
        factory.RevokeClient(applicant);
        Assert.Equal(HttpStatusCode.Unauthorized, (await applicant.GetAsync("/api/system/info")).StatusCode);
        using var valid = factory.CreateAuthenticatedClient();
        var token = valid.DefaultRequestHeaders.Authorization!.Parameter!;
        var parts = token.Split('.'); parts[1] = parts[1][..^1] + (parts[1][^1] == 'A' ? 'B' : 'A');
        valid.DefaultRequestHeaders.Authorization = new("Bearer", string.Join('.', parts));
        Assert.Equal(HttpStatusCode.Unauthorized, (await valid.GetAsync("/api/system/info")).StatusCode);
    }
}
