using System.Net;
using BizConnect.PlatformTenant.Application.AiAdministration;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class SubscriptionApiTests
{
    private static readonly DateTimeOffset Now = new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [Trait("Category", "Critical")]
    public async Task RegistrationThroughFutureTerm_EndToEndPreservesHistoryAndIsolation(bool changePlan, bool samePlan)
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        factory.ConfigureIntegration = builder => builder.ConfigureServices(services => services.AddSingleton<IAiAdministrationClient, PackageAiModelPolicyTests.Catalog>());
        factory.Clock.SetUtcNow(Now);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        var approved = await TenantActivationApiTests.CreateApprovedTenantAsync(factory, applicant, admin);
        var id = approved.Tenant.TenantId;
        Assert.Equal(TenantStatus.PENDING, approved.Tenant.Status);
        using var initialReader = factory.CreateAuthenticatedClient(tenantId: id, role: "ASSOCIATION_ADMIN");
        var initial = await AssertOperationRoundtrip(factory, initialReader, id, approved.Subscription.SubscriptionId, SubscriptionOperation.INITIAL);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, initial.Status);
        Assert.Null(initial.BillingInvoiceId);
        Assert.False(initial.PaymentVerified);
        var initialPayment = Payment(id, approved.Subscription.SubscriptionId);
        Assert.Equal("PROVISIONING", (await Pay(factory, initialPayment)).TenantStatus);
        Assert.Equal(0, await Transition(factory));
        initial = await AssertOperationRoundtrip(factory, initialReader, id, initial.SubscriptionId, SubscriptionOperation.INITIAL);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, initial.Status);
        Assert.True(initial.PaymentVerified);
        await using (var scope = factory.Services.CreateAsyncScope())
            Assert.Equal(1, (await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default)).Published);
        await Post<TenantActivationResult>(admin, $"/api/admin/tenants/{id}/complete-provisioning", null, HttpStatusCode.OK);
        using var tenant = factory.CreateAuthenticatedClient(tenantId: id, role: "ASSOCIATION_ADMIN");
        using var wrongTenant = factory.CreateAuthenticatedClient(tenantId: Guid.NewGuid(), role: "ASSOCIATION_ADMIN");
        using var profileUpdate = await tenant.PutAsJsonAsync($"/api/tenants/{id}/profile", new UpdateTenantProfileRequest("Phase 7", null, null, null, null, null, null), Json);
        Assert.Equal(HttpStatusCode.OK, profileUpdate.StatusCode);
        Assert.Equal("Phase 7", (await tenant.GetFromJsonAsync<TenantProfileResponse>($"/api/tenants/{id}/profile", Json))!.DisplayName);
        await Post<SupportRequestResponse>(tenant, $"/api/tenants/{id}/support-requests", new CreateSupportRequest("TECHNICAL", "Subscription question", "Review plan options"), HttpStatusCode.Created);
        var supportPage = await tenant.GetFromJsonAsync<PagedResponse<SupportRequestListItemResponse>>($"/api/tenants/{id}/support-requests/page?pageSize=1", Json);
        Assert.Single(supportPage!.Items);
        Assert.Equal(1, supportPage.TotalCount);
        Assert.Equal(HttpStatusCode.Forbidden, (await wrongTenant.GetAsync($"/api/tenants/{id}/support-requests/page")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await tenant.GetAsync($"/api/tenants/{id}/subscriptions?pageSize=101")).StatusCode);
        Assert.Equal(1, (await applicant.GetFromJsonAsync<PagedResponse<AssociationRegistrationListItemResponse>>("/api/association-registrations/mine/page", Json))!.TotalCount);
        using var otherApplicant = factory.CreateAuthenticatedClient();
        Assert.Equal(0, (await otherApplicant.GetFromJsonAsync<PagedResponse<AssociationRegistrationListItemResponse>>("/api/association-registrations/mine/page", Json))!.TotalCount);
        var current = await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/current", Json);
        var targetVersion = current!.PlanVersion.PlanVersionId;
        Guid? featureId = null;
        {
            var feature = await Post<FeatureDefinitionResponse>(admin, "/api/admin/platform/features", new CreateFeatureDefinitionRequest("AI_ACCESS", "AI access", null, CatalogStatus.ACTIVE), HttpStatusCode.Created);
            featureId = feature.FeatureId;
            var quota = await Post<QuotaDefinitionResponse>(admin, "/api/admin/platform/quotas", new CreateQuotaDefinitionRequest("ACTIVE_MEMBERS", "Active members", "hội viên", null), HttpStatusCode.Created);
            var targetPlanId = current.PlanVersion.PlanId;
            if (!samePlan)
                targetPlanId = (await Post<PlatformPlanResponse>(admin, "/api/admin/platform/plans", new CreatePlatformPlanRequest("NEXT_PLAN", "Next plan", null, CatalogStatus.ACTIVE), HttpStatusCode.Created)).PlanId;
            var version = await Post<PlanVersionResponse>(admin, $"/api/admin/platform/plans/{targetPlanId}/versions", new CreatePlanVersionRequest
            {
                VersionNo = samePlan ? 2 : 1,
                // Equal prices cannot classify the requested historical operation.
                PriceAmount = current.PlanVersion.PriceAmount,
                BillingPeriod = BillingPeriod.MONTHLY,
                EffectiveFrom = Now.AddHours(-1),
                Features = [new(feature.FeatureId)],
                AiModels = [new("local", "chat1")],
                Quotas = [new(quota.QuotaId, 10m)]
            }, HttpStatusCode.Created);
            targetVersion = version.PlanVersionId;
            await using var usageScope = factory.Services.CreateAsyncScope();
            await usageScope.ServiceProvider.GetRequiredService<ITenantUsageRecorder>().RecordAsync(
                new RecordTenantUsageSnapshot(id, quota.QuotaId, 50m, Now.AddDays(-1), Now, Now), default);
            // Old tenant exceptions must not hide a purchased target-plan quota warning.
            var legacyDb = usageScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            legacyDb.Add(BizConnect.PlatformTenant.Domain.Entities.TenantQuotaOverride.Create(
                id, quota.QuotaId, 1000m, "Historical capacity", Now, null, Guid.NewGuid(), Now));
            await legacyDb.SaveChangesAsync();
        }
        var route = $"/api/tenants/{id}/subscriptions/{(changePlan ? "change-plan" : "renew")}";
        var created = await Post<SubscriptionChangeResponse>(tenant, route, new RenewSubscriptionRequest(targetVersion), HttpStatusCode.Created);
        var next = created.Subscription;
        var expectedOperation = changePlan ? SubscriptionOperation.CHANGE_PLAN : SubscriptionOperation.RENEW;
        next = await AssertOperationRoundtrip(factory, tenant, id, next.SubscriptionId, expectedOperation);
        Assert.Equal(samePlan, next.PlanVersion.PlanId == current.PlanVersion.PlanId);
        Assert.NotEqual(current.PlanVersion.PlanVersionId, next.PlanVersion.PlanVersionId);
        Assert.Equal(samePlan ? 2 : 1, next.PlanVersion.VersionNo);
        if (changePlan)
        {
            Assert.Equal("USAGE_EXCEEDS_TARGET_QUOTA", Assert.Single(created.Warnings).Code);
            Assert.Equal(10m, created.Warnings[0].TargetLimit);
        }
        Assert.Equal(current.EndsAt, next.StartsAt);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, next.Status);
        Assert.False(next.PaymentVerified);
        Assert.Null(next.BillingInvoiceId);
        Assert.NotEqual(current.SubscriptionId, next.SubscriptionId);
        using var duplicateChange = await tenant.PostAsJsonAsync(route, new RenewSubscriptionRequest(targetVersion), Json);
        Assert.Equal(HttpStatusCode.Conflict, duplicateChange.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsJsonAsync($"/api/tenants/{id}/subscriptions/{current.SubscriptionId}/cancel", new CancelSubscriptionRequest("Stop"), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await tenant.PostAsJsonAsync($"/api/tenants/{id}/subscriptions/{next.SubscriptionId}/cancel", new CancelSubscriptionRequest("Stop", "IMMEDIATE"), Json)).StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var invoice = await db.OutboxMessages.SingleAsync(m => m.AggregateId == next.SubscriptionId && m.EventType == SubscriptionInvoiceRequest.EventType);
            Assert.Equal(OutboxMessageStatus.PENDING, invoice.Status);
            var request = JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(invoice.Payload, Json)!;
            Assert.Equal(next.PlanVersion.PriceAmount, request.Amount);
            Assert.DoesNotContain("currency", invoice.Payload);
            Assert.Equal(2, await db.TenantSubscriptions.CountAsync());
        }
        var futurePayment = Payment(id, next.SubscriptionId);
        Assert.Equal("PENDING_PAYMENT", (await Pay(factory, futurePayment)).SubscriptionStatus);
        var paidFuture = await AssertOperationRoundtrip(factory, tenant, id, next.SubscriptionId, expectedOperation);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, paidFuture.Status);
        Assert.Equal(futurePayment.InvoiceId, paidFuture.BillingInvoiceId);
        Assert.True(paidFuture.PaymentVerified);
        Assert.False(paidFuture.TenantOperational);
        Assert.True((await Pay(factory, futurePayment)).WasDuplicateEvent);
        // JSONB can reorder fields/whitespace; semantic event identity must survive normalization.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            using var document = JsonDocument.Parse(JsonSerializer.Serialize(futurePayment, Json));
            var reordered = document.RootElement.EnumerateObject().Reverse().ToDictionary(p => p.Name, p => p.Value.Clone());
            var serialized = JsonSerializer.Serialize(reordered, new JsonSerializerOptions { WriteIndented = true });
            if (db.Database.IsNpgsql())
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE inbox_messages SET payload = CAST({serialized} AS jsonb) WHERE event_id = {futurePayment.EventId}");
            else
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE inbox_messages SET payload = {serialized} WHERE event_id = {futurePayment.EventId}");
        }
        Assert.True((await Pay(factory, futurePayment)).WasDuplicateEvent);
        await Assert.ThrowsAsync<ConflictException>(() => Pay(factory, futurePayment with { InvoiceId = Guid.NewGuid() }));
        var before = await tenant.GetFromJsonAsync<EffectiveEntitlementsResponse>($"/api/tenants/{id}/entitlements", Json);
        if (featureId.HasValue) Assert.False(before!.Features.Single(f => f.FeatureId == featureId).IsEnabled);
        Assert.NotNull(await tenant.GetFromJsonAsync<EffectiveQuotasResponse>($"/api/tenants/{id}/quotas", Json));
        Assert.Equal(current.SubscriptionId, (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/current", Json))!.SubscriptionId);
        Assert.Equal(0, await Transition(factory));
        factory.Clock.SetUtcNow(next.StartsAt);
        Assert.Equal(2, await Transition(factory));
        Assert.Equal(0, await Transition(factory));
        Assert.Equal(next.SubscriptionId, (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/current", Json))!.SubscriptionId);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, (await AssertOperationRoundtrip(factory, tenant, id, next.SubscriptionId, expectedOperation)).Status);
        var after = await tenant.GetFromJsonAsync<EffectiveEntitlementsResponse>($"/api/tenants/{id}/entitlements", Json);
        if (featureId.HasValue) Assert.True(after!.Features.Single(f => f.FeatureId == featureId).IsEnabled);
        var history = await tenant.GetFromJsonAsync<PagedResponse<SubscriptionResponse>>($"/api/tenants/{id}/subscriptions?pageSize=1", Json);
        Assert.Equal(2, history!.TotalCount);
        Assert.Single(history.Items);
        var old = await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/{current.SubscriptionId}", Json);
        Assert.Equal(TenantSubscriptionStatus.EXPIRED, old!.Status);
        Assert.Equal(current.StartsAt, old.StartsAt);
        Assert.Equal(current.EndsAt, old.EndsAt);
        foreach (var suffix in new[] { "", "/current", $"/{next.SubscriptionId}" })
            Assert.Equal(HttpStatusCode.Forbidden, (await wrongTenant.GetAsync($"/api/tenants/{id}/subscriptions{suffix}")).StatusCode);
        using var unassigned = factory.CreateAuthenticatedClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await unassigned.GetAsync($"/api/tenants/{id}/subscriptions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/admin/tenants/{id}/subscriptions")).StatusCode);
        var cancelled = await Post<SubscriptionResponse>(tenant, $"/api/tenants/{id}/subscriptions/{next.SubscriptionId}/cancel", new CancelSubscriptionRequest("End service"), HttpStatusCode.OK);
        Assert.True(cancelled.CancelAtPeriodEnd);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, cancelled.Status);
        Assert.True(cancelled.TenantOperational);
        factory.Clock.SetUtcNow(next.EndsAt);
        Assert.Equal(1, await Transition(factory));
        Assert.Equal(HttpStatusCode.NotFound, (await tenant.GetAsync($"/api/tenants/{id}/subscriptions/current")).StatusCode);
        var ended = await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/{next.SubscriptionId}", Json);
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, ended!.Status);
        var historicalUsage = await tenant.GetFromJsonAsync<TenantUsageResponse[]>($"/api/tenants/{id}/usage", Json);
        if (changePlan) Assert.Null(Assert.Single(historicalUsage!).EffectiveLimit);
        await Post<TenantLifecycleResponse>(admin, $"/api/admin/tenants/{id}/start-closing", new { }, HttpStatusCode.OK);
        await Post<TenantLifecycleResponse>(admin, $"/api/admin/tenants/{id}/close", new { }, HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsJsonAsync(route, new RenewSubscriptionRequest(targetVersion), Json)).StatusCode);
        Assert.Equal(2, (await tenant.GetFromJsonAsync<PagedResponse<SubscriptionResponse>>($"/api/tenants/{id}/subscriptions", Json))!.TotalCount);
    }

    private static async Task<SubscriptionResponse> AssertOperationRoundtrip(PlatformTenantWebApplicationFactory factory,
        HttpClient client, Guid tenantId, Guid subscriptionId, SubscriptionOperation operation)
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var term = await db.TenantSubscriptions.AsNoTracking().SingleAsync(s => s.SubscriptionId == subscriptionId);
            Assert.Equal(operation, term.Operation);
            var invoice = await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.AggregateId == subscriptionId && m.EventType == SubscriptionInvoiceRequest.EventType);
            Assert.Equal(operation.ToString(), JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(invoice.Payload, Json)!.Operation);
        }
        var response = (await client.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{tenantId}/subscriptions/{subscriptionId}", Json))!;
        Assert.Equal(operation, response.Operation);
        Assert.Equal(response.BillingInvoiceId.HasValue, response.PaymentVerified);
        return response;
    }

    private static PlatformSubscriptionPaymentVerified Payment(Guid tenantId, Guid subscriptionId) => new(Guid.NewGuid(), Guid.NewGuid(), tenantId, subscriptionId, Now, Now, null);
    [Fact]
    [Trait("Category", "Critical")]
    public async Task PendingCancellation_AllowsReplacementAndClosingBlocksNewChanges()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        factory.ConfigureIntegration = builder => builder.ConfigureServices(services => services.AddSingleton<IAiAdministrationClient, PackageAiModelPolicyTests.Catalog>());
        factory.Clock.SetUtcNow(Now);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        var approved = await TenantActivationApiTests.CreateApprovedTenantAsync(factory, applicant, admin);
        var id = approved.Tenant.TenantId;
        await Pay(factory, Payment(id, approved.Subscription.SubscriptionId));
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default);
        await Post<TenantActivationResult>(admin, $"/api/admin/tenants/{id}/complete-provisioning", null, HttpStatusCode.OK);
        using var tenant = factory.CreateAuthenticatedClient(tenantId: id, role: "ASSOCIATION_ADMIN");
        var request = new RenewSubscriptionRequest(approved.Subscription.PlanVersionId);
        var route = $"/api/tenants/{id}/subscriptions/renew";
        var pending = await Post<SubscriptionChangeResponse>(tenant, route, request, HttpStatusCode.Created);
        var cancelled = await Post<SubscriptionResponse>(tenant, $"/api/tenants/{id}/subscriptions/{pending.Subscription.SubscriptionId}/cancel", new CancelSubscriptionRequest("Wrong selection"), HttpStatusCode.OK);
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, cancelled.Status);
        Assert.NotNull(cancelled.CancelledAt);
        Assert.Equal(pending.Subscription.StartsAt, cancelled.StartsAt);
        await Assert.ThrowsAsync<ConflictException>(() => Pay(factory, Payment(id, cancelled.SubscriptionId)));
        var replacement = await Post<SubscriptionChangeResponse>(tenant, route, request, HttpStatusCode.Created);
        Assert.NotEqual(cancelled.SubscriptionId, replacement.Subscription.SubscriptionId);
        await Post<SubscriptionResponse>(tenant, $"/api/tenants/{id}/subscriptions/{replacement.Subscription.SubscriptionId}/cancel", new CancelSubscriptionRequest("Stop pending order"), HttpStatusCode.OK);
        await Post<TenantLifecycleResponse>(admin, $"/api/admin/tenants/{id}/start-closing", new { }, HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsJsonAsync(route, request, Json)).StatusCode);
        var current = await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/current", Json);
        Assert.False(current!.TenantOperational);
        Assert.Equal(3, (await tenant.GetFromJsonAsync<PagedResponse<SubscriptionResponse>>($"/api/tenants/{id}/subscriptions", Json))!.TotalCount);
    }

    private static async Task<VerifiedPaymentResult> Pay(PlatformTenantWebApplicationFactory factory, PlatformSubscriptionPaymentVerified payment)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>().HandleAsync(payment, default);
    }
    private static async Task<int> Transition(PlatformTenantWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISubscriptionTermTransitionService>().TransitionDueAsync(50, default);
    }
    private static async Task<T> Post<T>(HttpClient client, string route, object? body, HttpStatusCode status)
    {
        using var response = body is null ? await client.PostAsync(route, null) : await client.PostAsJsonAsync(route, body, Json);
        Assert.True(response.StatusCode == status, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }
}
