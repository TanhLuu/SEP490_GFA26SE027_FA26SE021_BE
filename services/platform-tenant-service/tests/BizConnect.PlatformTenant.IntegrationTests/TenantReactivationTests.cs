using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class TenantReactivationTests
{
    private static readonly DateTimeOffset Now = new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [PostgreSqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClosedTenant_ReopensWithoutCurrentTerm_ButWorkspaceRequiresPaidRenewal(bool expired)
    {
        await using var host = new PlatformTenantWebApplicationFactory(true);
        host.Clock.SetUtcNow(Now);
        using var admin = host.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(host, admin, admin);
        using var invalidSuspension = await admin.PostAsJsonAsync($"/api/admin/tenants/{setup.TenantId}/suspend", new { });
        Assert.Equal(HttpStatusCode.BadRequest, invalidSuspension.StatusCode);
        var route = $"/api/admin/tenants/{setup.TenantId}";
        foreach (var operation in new[] { "start-closing", "close" })
        {
            using var response = await admin.PostAsync($"{route}/{operation}", content: null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        long version;
        int historyCount;
        int activationCount;
        DateTimeOffset termEnd;
        Guid planVersionId, originalSubscriptionId;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var tenant = await db.Tenants.Include(t => t.StatusHistory).SingleAsync(t => t.TenantId == setup.TenantId);
            Assert.NotNull(tenant.ClosedAt);
            version = tenant.Version;
            historyCount = tenant.StatusHistory.Count;
            activationCount = await db.OutboxMessages.CountAsync(m => m.EventType == IntegrationEventTypes.AssociationAdminAccessActivationRequested);
            var originalTerm = await db.TenantSubscriptions.SingleAsync(s => s.TenantId == setup.TenantId);
            termEnd = originalTerm.EndsAt;
            planVersionId = originalTerm.PlanVersionId;
            originalSubscriptionId = originalTerm.SubscriptionId;
        }
        if (expired) host.Clock.SetUtcNow(termEnd);

        using var wrongRole = host.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        using var unauthorized = await wrongRole.PostAsync($"{route}/reactivate", content: null);
        Assert.Equal(HttpStatusCode.Forbidden, unauthorized.StatusCode);
        using var result = await admin.PostAsync($"{route}/reactivate", content: null);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);

        {
            var reopened = (await result.Content.ReadFromJsonAsync<TenantLifecycleResponse>(Json))!;
            Assert.Equal(TenantStatus.ACTIVE, reopened.Status);
            Assert.Null(reopened.ClosedAt);
            Assert.Equal(version + 1, reopened.Version);
            using var replay = await admin.PostAsync($"{route}/reactivate", content: null);
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.True((await replay.Content.ReadFromJsonAsync<TenantLifecycleResponse>(Json))!.WasAlreadyApplied);
        }

        await using var verification = host.Services.CreateAsyncScope();
        var store = verification.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var stored = await store.Tenants.Include(t => t.StatusHistory).SingleAsync(t => t.TenantId == setup.TenantId);
        Assert.Equal(TenantStatus.ACTIVE, stored.Status);
        Assert.Equal(version + 1, stored.Version);
        Assert.Equal(historyCount + 1, stored.StatusHistory.Count);
        Assert.Contains(stored.StatusHistory, h => h.ToStatus == TenantStatus.CLOSED);
        Assert.Equal(activationCount + 1, await store.OutboxMessages.CountAsync(m => m.EventType == IntegrationEventTypes.AssociationAdminAccessActivationRequested));
        Assert.Equal(termEnd, (await store.TenantSubscriptions.SingleAsync(s => s.TenantId == setup.TenantId)).EndsAt);
        {
            Assert.Contains(stored.StatusHistory, h => h.FromStatus == TenantStatus.CLOSED && h.ToStatus == TenantStatus.ACTIVE);
            using var detail = await admin.GetAsync(route);
            detail.EnsureSuccessStatusCode();
            using var body = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
            Assert.False(body.RootElement.TryGetProperty("timezone", out _));
            Assert.False(body.RootElement.TryGetProperty("locale", out _));
            foreach (var entry in body.RootElement.GetProperty("statusHistory").EnumerateArray())
                Assert.Equal(JsonValueKind.Null, entry.GetProperty("reason").ValueKind);
        }
        using var tenantAdmin = host.CreateAuthenticatedClient(tenantId: setup.TenantId, role: "ASSOCIATION_ADMIN");
        var tenantRoute = $"/api/tenants/{setup.TenantId}";
        using var workspace = await tenantAdmin.GetAsync($"{tenantRoute}/profile");
        Assert.Equal(expired ? HttpStatusCode.Forbidden : HttpStatusCode.OK, workspace.StatusCode);
        if (expired)
        {
            using var renewal = await tenantAdmin.PostAsJsonAsync($"{tenantRoute}/subscriptions/renew", new RenewSubscriptionRequest(planVersionId, originalSubscriptionId), Json);
            Assert.True(renewal.StatusCode == HttpStatusCode.Created, await renewal.Content.ReadAsStringAsync());
            var term = (await renewal.Content.ReadFromJsonAsync<SubscriptionChangeResponse>(Json))!.Subscription;
            Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, term.Status);
            Assert.False(term.TenantOperational);
            Assert.Equal(termEnd, term.StartsAt);
            using var stillDenied = await tenantAdmin.GetAsync($"{tenantRoute}/profile");
            Assert.Equal(HttpStatusCode.Forbidden, stillDenied.StatusCode);
            await using var paymentScope = host.Services.CreateAsyncScope();
            await paymentScope.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>().HandleAsync(
                new(Guid.NewGuid(), Guid.NewGuid(), setup.TenantId, term.SubscriptionId, termEnd, termEnd, null), default);
            await paymentScope.ServiceProvider.GetRequiredService<ISubscriptionTermTransitionService>().TransitionDueAsync(20, default);
            using var restored = await tenantAdmin.GetAsync($"{tenantRoute}/profile");
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        }
        var model = store.Model.FindEntityType(typeof(BizConnect.PlatformTenant.Domain.Entities.Tenant))!;
        Assert.Null(model.FindProperty("Timezone"));
        Assert.Null(model.FindProperty("Locale"));
        Assert.NotNull(store.Model.FindEntityType(typeof(BizConnect.PlatformTenant.Domain.Entities.TenantStatusHistory))!.FindProperty("Reason"));
    }
}
