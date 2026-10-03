using System.Net;
using System.Net.Http.Json;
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

public sealed class SubscriptionSchemaCharacterizationTests
{
    private static readonly DateTimeOffset Now = new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task CancellationIntent_SurvivesReload_AndDiffersFromNaturalExpiry(int workerDelayHours)
    {
        SubscriptionResponse? baseline = null;
        // Separate databases allow identical periods and setup, with only the cancellation action differing.
        foreach (var explicitlyCancel in new[] { false, true })
        {
            await using var factory = new PlatformTenantWebApplicationFactory(true);
            using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
            var active = await CreateActive(factory, admin);
            using var tenant = factory.CreateAuthenticatedClient(tenantId: active.TenantId, role: "ASSOCIATION_ADMIN");
            baseline ??= active;
            Assert.Equal(baseline.Status, active.Status);
            Assert.Equal(baseline.StartsAt, active.StartsAt);
            Assert.Equal(baseline.EndsAt, active.EndsAt);
            Assert.False(active.AutoRenew);
            if (explicitlyCancel)
            {
                await Cancel(tenant, active, "Original cancellation reason");
                factory.Clock.SetUtcNow(Now.AddHours(1));
                await Cancel(tenant, active, "Retry must not replace the reason");
            }

            var before = await Reload(factory, tenant, active);
            Assert.Equal(TenantSubscriptionStatus.ACTIVE, before.Status);
            Assert.Equal(explicitlyCancel, before.CancelAtPeriodEnd);
            Assert.False(before.AutoRenew);
            Assert.Null(before.CancelledAt);
            Assert.Equal(explicitlyCancel ? "Original cancellation reason" : null, before.CancellationReason);
            factory.Clock.SetUtcNow(active.EndsAt.AddTicks(-1));
            Assert.True((await Reload(factory, tenant, active)).TenantOperational);
            Assert.Equal(0, await Transition(factory));

            factory.Clock.SetUtcNow(active.EndsAt);
            Assert.False((await Reload(factory, tenant, active)).TenantOperational);
            var processedAt = active.EndsAt.AddHours(workerDelayHours);
            factory.Clock.SetUtcNow(processedAt);
            Assert.Equal(1, await Transition(factory));
            Assert.Equal(0, await Transition(factory));
            var ended = await Reload(factory, tenant, active);
            Assert.Equal(explicitlyCancel ? TenantSubscriptionStatus.CANCELLED : TenantSubscriptionStatus.EXPIRED, ended.Status);
            Assert.Equal(before.CancellationReason, ended.CancellationReason);
            Assert.Equal(explicitlyCancel ? active.EndsAt : (DateTimeOffset?)null, ended.CancelledAt);
            Assert.Equal(processedAt, ended.UpdatedAt);
            if (explicitlyCancel && workerDelayHours > 0)
                Assert.NotEqual(ended.CancelledAt, ended.UpdatedAt);
            Assert.False(ended.TenantOperational);
        }
    }

    [Fact]
    public async Task PendingCancellation_PreservesReasonAndProcessingTime_AndNeverActivates()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var active = await CreateActive(factory, admin);
        using var tenant = factory.CreateAuthenticatedClient(tenantId: active.TenantId, role: "ASSOCIATION_ADMIN");
        var future = (await Post<SubscriptionChangeResponse>(tenant, $"/api/tenants/{active.TenantId}/subscriptions/renew",
            new RenewSubscriptionRequest(active.PlanVersion.PlanVersionId), HttpStatusCode.Created)).Subscription;
        await Pay(factory, future);
        var cancelledAt = Now.AddHours(2);
        factory.Clock.SetUtcNow(cancelledAt);
        foreach (var invalidReason in new[] { "", " ", new string('x', 2001) })
        {
            using var response = await tenant.PostAsJsonAsync(CancelRoute(future), new CancelSubscriptionRequest(invalidReason), Json);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        var reason = new string('r', 2000);
        await Cancel(tenant, future, reason);
        factory.Clock.SetUtcNow(cancelledAt.AddHours(1));
        await Cancel(tenant, future, "Idempotent retry");
        var cancelled = await Reload(factory, tenant, future);
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, cancelled.Status);
        Assert.False(cancelled.CancelAtPeriodEnd);
        Assert.Equal(reason, cancelled.CancellationReason);
        Assert.Equal(cancelledAt, cancelled.CancelledAt);
        Assert.Equal(cancelledAt, cancelled.UpdatedAt);
        Assert.True(cancelled.PaymentVerified);
        Assert.Equal(future.StartsAt, cancelled.StartsAt);
        Assert.Equal(future.EndsAt, cancelled.EndsAt);
        factory.Clock.SetUtcNow(future.StartsAt);
        Assert.Equal(1, await Transition(factory)); // Only the old active term expires.
        var reloaded = await Reload(factory, tenant, future);
        Assert.Equal(cancelled, reloaded);
        Assert.False(reloaded.TenantOperational);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClosedTenant_IsSkippedByTransition_WithPaidFutureOrScheduledCancellation(bool scheduledCancellation)
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var active = await CreateActive(factory, admin);
        using var tenant = factory.CreateAuthenticatedClient(tenantId: active.TenantId, role: "ASSOCIATION_ADMIN");
        var observed = active;
        if (scheduledCancellation)
            await Cancel(tenant, active, "Close after term");
        else
        {
            observed = (await Post<SubscriptionChangeResponse>(tenant, $"/api/tenants/{active.TenantId}/subscriptions/renew",
                new RenewSubscriptionRequest(active.PlanVersion.PlanVersionId), HttpStatusCode.Created)).Subscription;
            await Pay(factory, observed);
        }
        await Post<TenantLifecycleResponse>(admin, $"/api/admin/tenants/{active.TenantId}/start-closing", new TenantLifecycleRequest("Closing"));
        await Post<TenantLifecycleResponse>(admin, $"/api/admin/tenants/{active.TenantId}/close", new TenantLifecycleRequest("Closed"));
        var closed = await Reload(factory, tenant, observed);
        Assert.False(closed.TenantOperational);
        factory.Clock.SetUtcNow(active.EndsAt.AddHours(2));
        Assert.Equal(0, await Transition(factory));
        var after = await Reload(factory, tenant, observed);
        Assert.Equal(closed, after);
        Assert.Equal(scheduledCancellation ? TenantSubscriptionStatus.ACTIVE : TenantSubscriptionStatus.PENDING_PAYMENT, after.Status);
        Assert.Equal(scheduledCancellation, after.CancelAtPeriodEnd);
        Assert.Null(after.CancelledAt);
        Assert.True(after.PaymentVerified);
        Assert.False(after.TenantOperational);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(TenantStatus.CLOSED, (await db.Tenants.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, (await db.TenantSubscriptions.AsNoTracking().SingleAsync(s => s.SubscriptionId == active.SubscriptionId)).Status);
    }

    private static async Task<SubscriptionResponse> CreateActive(PlatformTenantWebApplicationFactory factory, HttpClient admin)
    {
        factory.Clock.SetUtcNow(Now);
        using var applicant = factory.CreateAuthenticatedClient();
        var approved = await TenantActivationApiTests.CreateApprovedTenantAsync(applicant, admin);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>().HandleAsync(
                new(Guid.NewGuid(), Guid.NewGuid(), approved.Tenant.TenantId, approved.Subscription.SubscriptionId, Now, Now, null), default);
            await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default);
        }
        await Post<TenantActivationResult>(admin, $"/api/admin/tenants/{approved.Tenant.TenantId}/complete-provisioning", null);
        using var tenant = factory.CreateAuthenticatedClient(tenantId: approved.Tenant.TenantId, role: "ASSOCIATION_ADMIN");
        var active = (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{approved.Tenant.TenantId}/subscriptions/current", Json))!;
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, active.Status);
        return active;
    }

    private static async Task Pay(PlatformTenantWebApplicationFactory factory, SubscriptionResponse term)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>().HandleAsync(
            new(Guid.NewGuid(), Guid.NewGuid(), term.TenantId, term.SubscriptionId, Now, Now, null), default);
    }

    private static async Task<SubscriptionResponse> Reload(PlatformTenantWebApplicationFactory factory, HttpClient client, SubscriptionResponse term)
    {
        // Neither this context nor the HTTP request reuses the scope that performed the mutation.
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var stored = await db.TenantSubscriptions.AsNoTracking().SingleAsync(s => s.SubscriptionId == term.SubscriptionId);
        var response = (await client.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{term.TenantId}/subscriptions/{term.SubscriptionId}", Json))!;
        Assert.Equal(stored.Status, response.Status);
        Assert.Equal(stored.CancelAtPeriodEnd, response.CancelAtPeriodEnd);
        Assert.Equal(stored.CancellationReason, response.CancellationReason);
        Assert.Equal(stored.CancelledAt, response.CancelledAt);
        Assert.Equal(stored.UpdatedAt, response.UpdatedAt);
        Assert.Equal(stored.BillingInvoiceId.HasValue, response.PaymentVerified);
        return response;
    }

    private static string CancelRoute(SubscriptionResponse term) => $"/api/tenants/{term.TenantId}/subscriptions/{term.SubscriptionId}/cancel";
    private static Task<SubscriptionResponse> Cancel(HttpClient client, SubscriptionResponse term, string reason) =>
        Post<SubscriptionResponse>(client, CancelRoute(term), new CancelSubscriptionRequest(reason));

    private static async Task<int> Transition(PlatformTenantWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISubscriptionTermTransitionService>().TransitionDueAsync(50, default);
    }

    private static async Task<T> Post<T>(HttpClient client, string route, object? body, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = body is null ? await client.PostAsync(route, null) : await client.PostAsJsonAsync(route, body, Json);
        Assert.True(response.StatusCode == expected, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }
}
