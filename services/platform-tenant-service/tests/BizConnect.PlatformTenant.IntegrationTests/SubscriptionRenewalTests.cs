using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class SubscriptionRenewalTests
{
    private static readonly DateTimeOffset Now = new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [PostgreSqlTheory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Renewal_resolves_same_plan_on_server_and_requires_review_after_configuration_changes(bool expired, bool changed)
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        factory.Clock.SetUtcNow(Now);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var setup = await TenantActivationApiTests.CreateApprovedTenantAsync(factory, admin, admin);
        var tenantId = setup.Tenant.TenantId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>().HandleAsync(
                new(Guid.NewGuid(), Guid.NewGuid(), tenantId, setup.Subscription.SubscriptionId, Now, Now, null), default);
            await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default);
        }
        using var provision = await admin.PostAsync($"/api/admin/tenants/{tenantId}/complete-provisioning", null);
        Assert.Equal(HttpStatusCode.OK, provision.StatusCode);
        using var tenant = factory.CreateAuthenticatedClient(tenantId: tenantId, role: "ASSOCIATION_ADMIN");
        var prefix = $"/api/tenants/{tenantId}/subscriptions";
        var original = (await tenant.GetFromJsonAsync<SubscriptionResponse>($"{prefix}/current", Json))!;
        var clock = expired ? original.EndsAt.AddDays(2) : Now;
        factory.Clock.SetUtcNow(clock);
        Guid targetId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var feature = FeatureDefinition.Create("MEMBERSHIP_ACTIVATION", "Quản lý hội viên", null, CatalogStatus.ACTIVE);
            var quota = QuotaDefinition.Create("ACTIVE_MEMBERS", "Số hội viên", "hội viên", null);
            var target = PlanVersion.Create(original.PlanVersion.PlanId, 2, changed ? 600000 : original.PlanVersion.PriceAmount,
                BillingPeriod.MONTHLY, clock, null, clock, changed ? [feature.FeatureId] : [], changed ? [(quota.QuotaId, 12m)] : []);
            targetId = target.PlanVersionId;
            var future = PlanVersion.Create(target.PlanId, 3, 900000, BillingPeriod.MONTHLY, clock.AddMonths(6), null, clock, [], []);
            db.AddRange(feature, quota, target, future);
            await db.SaveChangesAsync();
        }
        var preview = (await tenant.GetFromJsonAsync<SubscriptionRenewalPreviewResponse>($"{prefix}/renewal-preview", Json))!;
        Assert.Equal(original.SubscriptionId, preview.SubscriptionId);
        Assert.Equal(original.PlanVersion.PlanId, preview.RenewalConfiguration.PlanId);
        Assert.Equal(targetId, preview.RenewalConfiguration.PlanVersionId);
        Assert.Equal(changed, preview.PriceChanged); Assert.Equal(changed, preview.BenefitsChanged);
        Assert.Equal(expired ? clock : original.EndsAt, preview.StartsAt);
        Assert.Equal(TenantSubscription.CalculateEndsAt(preview.StartsAt, BillingPeriod.MONTHLY), preview.EndsAt);
        if (changed) Assert.Equal(12m, Assert.Single(preview.RenewalConfiguration.Quotas).LimitValue);
        using var wrongTenant = factory.CreateAuthenticatedClient(tenantId: Guid.NewGuid(), role: "ASSOCIATION_ADMIN");
        using var reader = factory.CreateAuthenticatedClient(tenantId: tenantId, role: "CUSTOM_STAFF", permissions: [TenantPermissions.SubscriptionRead]);
        Assert.Equal(HttpStatusCode.Forbidden, (await wrongTenant.GetAsync($"{prefix}/renewal-preview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync($"{prefix}/renewal-preview")).StatusCode);
        var request = new RenewSubscriptionRequest(targetId, original.SubscriptionId);
        Assert.Equal(HttpStatusCode.Forbidden, (await wrongTenant.PostAsJsonAsync($"{prefix}/renew", request, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync($"{prefix}/renew", request, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await tenant.PostAsJsonAsync($"{prefix}/renew", new { }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await tenant.PostAsJsonAsync($"{prefix}/renew", new { targetPlanVersionId = targetId }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsJsonAsync($"{prefix}/renew", request with { ExpectedPlanVersionId = Guid.NewGuid() }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsJsonAsync($"{prefix}/renew", request with { ExpectedSubscriptionId = Guid.NewGuid() }, Json)).StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            Assert.Equal(1, await db.TenantSubscriptions.CountAsync()); // Preview/rejections never create an invoice or term.
            var plan = await db.PlatformPlans.SingleAsync(p => p.PlanId == original.PlanVersion.PlanId);
            plan.UpdateMetadata(plan.Name, plan.Description, CatalogStatus.INACTIVE);
            await db.SaveChangesAsync();
        }
        using var stopped = await tenant.GetAsync($"{prefix}/renewal-preview");
        Assert.Equal(HttpStatusCode.BadRequest, stopped.StatusCode);
        Assert.Equal("SUBSCRIPTION_RENEWAL_UNAVAILABLE", (await stopped.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await tenant.PostAsJsonAsync($"{prefix}/renew", request, Json)).StatusCode);
        Guid latestId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var plan = await db.PlatformPlans.SingleAsync(p => p.PlanId == original.PlanVersion.PlanId);
            plan.UpdateMetadata(plan.Name, plan.Description, CatalogStatus.ACTIVE);
            var latest = PlanVersion.Create(plan.PlanId, 4, 700000, BillingPeriod.MONTHLY, clock, null, clock, [], []);
            latestId = latest.PlanVersionId;
            db.Add(latest); await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsJsonAsync($"{prefix}/renew", request, Json)).StatusCode);
        var refreshed = (await tenant.GetFromJsonAsync<SubscriptionRenewalPreviewResponse>($"{prefix}/renewal-preview", Json))!;
        Assert.Equal(latestId, refreshed.RenewalConfiguration.PlanVersionId);
        using var purchase = await tenant.PostAsJsonAsync($"{prefix}/renew", new RenewSubscriptionRequest(latestId, refreshed.SubscriptionId), Json);
        Assert.True(purchase.StatusCode == HttpStatusCode.Created, await purchase.Content.ReadAsStringAsync());
        var created = (await purchase.Content.ReadFromJsonAsync<SubscriptionChangeResponse>(Json))!.Subscription;
        Assert.Equal(latestId, created.PlanVersion.PlanVersionId); Assert.Equal(refreshed.StartsAt, created.StartsAt);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, created.Status); Assert.False(created.PaymentVerified);
        Assert.False(created.ActivatesImmediatelyOnPayment);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsJsonAsync($"{prefix}/renew", request, Json)).StatusCode);
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(2, await verify.TenantSubscriptions.CountAsync());
        Assert.Equal(2, await verify.OutboxMessages.CountAsync(m => m.EventType == SubscriptionInvoiceRequest.EventType));
        var retained = await verify.TenantSubscriptions.SingleAsync(s => s.SubscriptionId == original.SubscriptionId);
        Assert.Equal(original.StartsAt, retained.StartsAt); Assert.Equal(original.EndsAt, retained.EndsAt);
        Assert.Equal(original.BillingInvoiceId, retained.BillingInvoiceId);
    }
}
