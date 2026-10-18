using System.Net;
using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class AssociationOnboardingProgressTests
{
    [PostgreSqlFact]
    public async Task Owned_reads_follow_real_tenant_and_initial_subscription_without_changing_registration_status()
    {
        // TestServer and SQLite in memory only; no local PostgreSQL writes or external services.
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var now = factory.Clock.GetUtcNow();
        var registration = AssociationRegistration.CreatePendingAssignment(ownerId, "Assigned association", null,
            "contact@example.test", null, null, "Administrator", "owner@example.test", null, now);
        registration.EstablishBySuperAdmin(tenantId, Guid.NewGuid(), now);
        var tenant = Tenant.CreatePending(tenantId, "TEN-PROGRESS", registration.LegalName, Guid.NewGuid(), now);
        var plan = PlatformPlan.Create("PROGRESS", "Progress plan", null, CatalogStatus.ACTIVE, now);
        var version = PlanVersion.Create(plan.PlanId, 1, 100, BillingPeriod.MONTHLY, now, null, now, [], []);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            db.AddRange(registration, tenant, plan, version);
            await db.SaveChangesAsync();
            // Pre-cleanup history remains readable without retaining old runtime enum states.
            await db.Database.ExecuteSqlRawAsync("UPDATE association_registration_history SET to_status = 'APPROVED'");
        }
        using var owner = factory.CreateAuthenticatedClient(accountId: ownerId);
        using var stranger = factory.CreateAuthenticatedClient();
        var route = $"/api/association-registrations/{registration.AssociationRegistrationId}";
        await AssertProgress(owner, route, "PENDING", null);
        using (var detail = await owner.GetAsync(route))
        {
            using var body = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
            Assert.All(body.RootElement.GetProperty("history").EnumerateArray(),
                item => Assert.Equal("APPROVED", item.GetProperty("toStatus").GetString()));
            foreach (var retiredField in new[] { "documents", "informationRequests", "submittedAt", "rejectionReason", "reviewedAt", "reviewedByAccountId" })
                Assert.False(body.RootElement.TryGetProperty(retiredField, out _));
            Assert.True(body.RootElement.TryGetProperty("establishedAt", out _));
            Assert.True(body.RootElement.TryGetProperty("establishedByAccountId", out _));
        }
        using var denied = await stranger.GetAsync(route);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        foreach (var list in new[] { "/api/association-registrations/mine/page?page=1&pageSize=10" })
        {
            using var response = await stranger.GetAsync(list);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(0, (body.RootElement.ValueKind == JsonValueKind.Array
                ? body.RootElement : body.RootElement.GetProperty("items")).GetArrayLength());
        }
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var owned = await db.AssociationRegistrations.SingleAsync();
            owned.SelectInitialPlan(version.PlanVersionId, ownerId, now);
            db.Add(TenantSubscription.CreateInitial(tenantId, version.PlanVersionId, BillingPeriod.MONTHLY, now));
            await db.SaveChangesAsync();
        }
        await AssertProgress(owner, route, "PENDING", "PENDING_PAYMENT");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            (await db.Tenants.SingleAsync()).StartProvisioning(now);
            await db.SaveChangesAsync();
        }
        await AssertProgress(owner, route, "PROVISIONING", "PENDING_PAYMENT");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var subscription = await db.TenantSubscriptions.SingleAsync();
            subscription.ConfirmVerifiedPayment(Guid.NewGuid(), now);
            subscription.Activate(now, BillingPeriod.MONTHLY);
            (await db.Tenants.SingleAsync()).Activate(now);
            await db.SaveChangesAsync();
        }
        await AssertProgress(owner, route, "ACTIVE", "ACTIVE");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var active = await db.Tenants.SingleAsync();
            active.StartClosing(Guid.NewGuid(), now);
            active.Close(Guid.NewGuid(), now);
            await db.SaveChangesAsync();
        }
        await AssertProgress(owner, route, "CLOSED", "ACTIVE");
    }

    private static async Task AssertProgress(HttpClient owner, string detailRoute, string tenantStatus, string? subscriptionStatus)
    {
        foreach (var route in new[] { detailRoute, "/api/association-registrations/mine/page?page=1&pageSize=10" })
        {
            using var response = await owner.GetAsync(route);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var item = route == detailRoute ? json.RootElement
                : json.RootElement.ValueKind == JsonValueKind.Array ? json.RootElement[0]
                : json.RootElement.GetProperty("items")[0];
            Assert.Equal("ESTABLISHED", item.GetProperty("status").GetString());
            var activation = item.GetProperty("activation");
            Assert.Equal(tenantStatus, activation.GetProperty("tenantStatus").GetString());
            Assert.Equal(subscriptionStatus, activation.GetProperty("initialSubscriptionStatus").GetString());
        }
    }
}
