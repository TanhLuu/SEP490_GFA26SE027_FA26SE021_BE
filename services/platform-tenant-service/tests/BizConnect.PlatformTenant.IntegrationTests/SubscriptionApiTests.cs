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

[Collection("PostgreSql verification")]
public sealed class SubscriptionApiTests
{
    private static readonly DateTimeOffset Now = new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [PostgreSqlTheory]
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
        using var profileUpdate = await tenant.PutAsJsonAsync($"/api/tenants/{id}/profile", new UpdateTenantProfileRequest("Phase 7", (await tenant.GetFromJsonAsync<TenantProfileResponse>($"/api/tenants/{id}/profile", Json))!.UpdatedAt), Json);
        Assert.Equal(HttpStatusCode.OK, profileUpdate.StatusCode);
        Assert.Equal("Phase 7", (await tenant.GetFromJsonAsync<TenantProfileResponse>($"/api/tenants/{id}/profile", Json))!.Description);
        await Post<SupportRequestResponse>(tenant, $"/api/tenants/{id}/support-requests", new CreateSupportRequest("PLATFORM_TECHNICAL", "Subscription question", "Review plan options"), HttpStatusCode.Created);
        var supportPage = await tenant.GetFromJsonAsync<PagedResponse<SupportRequestListItemResponse>>($"/api/tenants/{id}/support-requests/page?pageSize=1", Json);
        Assert.Single(supportPage!.Items);
        Assert.Equal(1, supportPage.TotalCount);
        var targetOptions = await tenant.GetFromJsonAsync<SupportTargetPage>($"/api/tenants/{id}/support-requests/targets?category=PLATFORM_SUBSCRIPTION", Json);
        Assert.Contains(targetOptions!.Items, item => item.Id == initial.SubscriptionId);
        var linked = await Post<SupportRequestResponse>(tenant, $"/api/tenants/{id}/support-requests",
            new CreateSupportRequest("PLATFORM_SUBSCRIPTION", "Exact subscription", "Review this term", RelatedObjectId: initial.SubscriptionId), HttpStatusCode.Created);
        var context = await admin.GetFromJsonAsync<SupportHandlerContext>($"/api/admin/support-requests/{linked.SupportRequestId}/context", Json);
        Assert.Equal("ADMIN_SUBSCRIPTION", Assert.Single(context!.Actions).Code);
        Assert.Equal(initial.SubscriptionId, (await admin.GetFromJsonAsync<SubscriptionResponse>($"/api/admin/tenants/{id}/subscriptions/{initial.SubscriptionId}", Json))!.SubscriptionId);
        Assert.Equal(HttpStatusCode.Forbidden, (await tenant.GetAsync($"/api/admin/tenants/{id}/subscriptions/{initial.SubscriptionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/tenants/{Guid.NewGuid()}/subscriptions/{initial.SubscriptionId}")).StatusCode);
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
            var membershipFeature = await Post<FeatureDefinitionResponse>(admin, "/api/admin/platform/features", new CreateFeatureDefinitionRequest("MEMBERSHIP_ACTIVATION", "Hội viên", null, CatalogStatus.ACTIVE), HttpStatusCode.Created);
            featureId = feature.FeatureId;
            var quota = await Post<QuotaDefinitionResponse>(admin, "/api/admin/platform/quotas", new CreateQuotaDefinitionRequest("ACTIVE_MEMBERS", "Active members", "hội viên", null), HttpStatusCode.Created);
            var targetPlanId = current.PlanVersion.PlanId;
            var aiQuota = await Post<QuotaDefinitionResponse>(admin, "/api/admin/platform/quotas", new CreateQuotaDefinitionRequest("AI_QUESTIONS_PER_MEMBER_MONTH", "Lượt hỏi AI", "lượt", null), HttpStatusCode.Created);
            if (!samePlan)
                targetPlanId = (await Post<PlatformPlanResponse>(admin, "/api/admin/platform/plans", new CreatePlatformPlanRequest("NEXT_PLAN", "Next plan", null, CatalogStatus.ACTIVE), HttpStatusCode.Created)).PlanId;
            var version = await Post<PlanVersionResponse>(admin, $"/api/admin/platform/plans/{targetPlanId}/versions", new CreatePlanVersionRequest
            {
                VersionNo = samePlan ? 2 : 1,
                // Equal prices cannot classify the requested historical operation.
                PriceAmount = current.PlanVersion.PriceAmount,
                BillingPeriod = BillingPeriod.MONTHLY,
                EffectiveFrom = Now.AddHours(-1),
                Features = [new(feature.FeatureId), new(membershipFeature.FeatureId)],
                AiModels = [new("local", "chat1")],
                Quotas = [new(quota.QuotaId, 10m), new(aiQuota.QuotaId, 1000m)]
            }, HttpStatusCode.Created);
            targetVersion = version.PlanVersionId;
            TestLiveUsage.ForTenant(id, 50);
        }
        var route = $"/api/tenants/{id}/subscriptions/{(changePlan ? "change-plan" : "renew")}";
        object purchase = changePlan ? new ChangeSubscriptionPlanRequest(targetVersion, true) : new RenewSubscriptionRequest(targetVersion, current.SubscriptionId);
        if (!changePlan)
        {
            var preview = (await tenant.GetFromJsonAsync<SubscriptionRenewalPreviewResponse>($"/api/tenants/{id}/subscriptions/renewal-preview", Json))!;
            Assert.Equal(targetVersion, preview.RenewalConfiguration.PlanVersionId);
            Assert.Equal(current.SubscriptionId, preview.SubscriptionId);
            Assert.Equal(current.EndsAt, preview.StartsAt);
        }
        if (changePlan)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await tenant.PostAsJsonAsync(route, new ChangeSubscriptionPlanRequest(targetVersion), Json)).StatusCode);
            Assert.Equal(current.SubscriptionId, (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/current", Json))!.SubscriptionId);
        }
        var created = await Post<SubscriptionChangeResponse>(tenant, route, purchase, HttpStatusCode.Created);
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
        Assert.Equal(changePlan ? Now : current.EndsAt, next.StartsAt);
        Assert.Equal(changePlan, next.ActivatesImmediatelyOnPayment);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, next.Status);
        Assert.False(next.PaymentVerified);
        Assert.Null(next.BillingInvoiceId);
        Assert.NotEqual(current.SubscriptionId, next.SubscriptionId);
        Assert.Equal(current.SubscriptionId, (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/current", Json))!.SubscriptionId);
        using var duplicateChange = await tenant.PostAsJsonAsync(route, purchase, Json);
        Assert.Equal(HttpStatusCode.Conflict, duplicateChange.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsync($"/api/tenants/{id}/subscriptions/{current.SubscriptionId}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await wrongTenant.PostAsync($"/api/tenants/{id}/subscriptions/{next.SubscriptionId}/cancel", null)).StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var invoice = await db.OutboxMessages.SingleAsync(m => m.AggregateId == next.SubscriptionId && m.EventType == SubscriptionInvoiceRequest.EventType);
            Assert.Equal(OutboxMessageStatus.PENDING, invoice.Status);
            var request = JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(invoice.Payload, Json)!;
            Assert.Equal(next.PlanVersion.PriceAmount, request.Amount);
            Assert.Equal(changePlan, request.ActivateImmediately);
            Assert.DoesNotContain("currency", invoice.Payload);
            Assert.Equal(2, await db.TenantSubscriptions.CountAsync());
        }
        var futurePayment = Payment(id, next.SubscriptionId);
        Assert.Equal(changePlan ? "ACTIVE" : "PENDING_PAYMENT", (await Pay(factory, futurePayment)).SubscriptionStatus);
        var paidFuture = await AssertOperationRoundtrip(factory, tenant, id, next.SubscriptionId, expectedOperation);
        Assert.Equal(changePlan ? TenantSubscriptionStatus.ACTIVE : TenantSubscriptionStatus.PENDING_PAYMENT, paidFuture.Status);
        Assert.Equal(futurePayment.InvoiceId, paidFuture.BillingInvoiceId);
        Assert.True(paidFuture.PaymentVerified);
        Assert.True((await Pay(factory, initialPayment with { EventId = Guid.NewGuid() })).WasAlreadyHandled);
        Assert.Equal(changePlan, paidFuture.TenantOperational);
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
        if (featureId.HasValue) Assert.Equal(changePlan, before!.Features.Single(f => f.FeatureId == featureId).IsEnabled);
        Assert.NotNull(await tenant.GetFromJsonAsync<EffectiveQuotasResponse>($"/api/tenants/{id}/quotas", Json));
        Assert.Equal(changePlan ? next.SubscriptionId : current.SubscriptionId, (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/current", Json))!.SubscriptionId);
        Assert.Equal(0, await Transition(factory));
        factory.Clock.SetUtcNow(next.StartsAt);
        Assert.Equal(changePlan ? 0 : 2, await Transition(factory));
        Assert.Equal(0, await Transition(factory));
        Assert.Equal(next.SubscriptionId, (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/current", Json))!.SubscriptionId);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, (await AssertOperationRoundtrip(factory, tenant, id, next.SubscriptionId, expectedOperation)).Status);
        var after = await tenant.GetFromJsonAsync<EffectiveEntitlementsResponse>($"/api/tenants/{id}/entitlements", Json);
        if (featureId.HasValue) Assert.True(after!.Features.Single(f => f.FeatureId == featureId).IsEnabled);
        var history = await tenant.GetFromJsonAsync<PagedResponse<SubscriptionResponse>>($"/api/tenants/{id}/subscriptions?pageSize=1", Json);
        Assert.Equal(2, history!.TotalCount);
        Assert.Single(history.Items);
        var old = await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/{current.SubscriptionId}", Json);
        Assert.Equal(changePlan ? TenantSubscriptionStatus.CANCELLED : TenantSubscriptionStatus.EXPIRED, old!.Status);
        Assert.Equal(current.StartsAt, old.StartsAt);
        Assert.Equal(current.EndsAt, old.EndsAt);
        foreach (var suffix in new[] { "", "/current", $"/{next.SubscriptionId}" })
            Assert.Equal(HttpStatusCode.Forbidden, (await wrongTenant.GetAsync($"/api/tenants/{id}/subscriptions{suffix}")).StatusCode);
        using var unassigned = factory.CreateAuthenticatedClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await unassigned.GetAsync($"/api/tenants/{id}/subscriptions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/admin/tenants/{id}/subscriptions")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsync($"/api/tenants/{id}/subscriptions/{next.SubscriptionId}/cancel", null)).StatusCode);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/{next.SubscriptionId}", Json))!.Status);
        factory.Clock.SetUtcNow(next.EndsAt);
        Assert.Equal(1, await Transition(factory));
        Assert.Equal(HttpStatusCode.NotFound, (await tenant.GetAsync($"/api/tenants/{id}/subscriptions/current")).StatusCode);
        var ended = await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{id}/subscriptions/{next.SubscriptionId}", Json);
        Assert.Equal(TenantSubscriptionStatus.EXPIRED, ended!.Status);
        Assert.Null(ended.CancelledAt);
        // A new delivery identity for the same verified invoice must not revive or reject an ended term.
        Assert.True((await Pay(factory, futurePayment with { EventId = Guid.NewGuid() })).WasAlreadyHandled);
        // Usage is live, not a historical ledger; it requires a currently effective plan.
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.GetAsync($"/api/tenants/{id}/usage")).StatusCode);
        await Post<TenantLifecycleResponse>(admin, $"/api/admin/tenants/{id}/start-closing", new { }, HttpStatusCode.OK);
        await Post<TenantLifecycleResponse>(admin, $"/api/admin/tenants/{id}/close", new { }, HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsJsonAsync(route, purchase, Json)).StatusCode);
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
    [PostgreSqlTheory]
    [InlineData(SubscriptionOperation.CHANGE_PLAN)]
    [InlineData(SubscriptionOperation.RENEW)]
    public async Task Paid_term_requires_explicit_activation_and_never_creates_another_invoice_or_restarts_on_retry(SubscriptionOperation operation)
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        factory.Clock.SetUtcNow(Now);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true);
        var approved = await TenantActivationApiTests.CreateApprovedTenantAsync(factory, applicant, admin, billingPeriod: BillingPeriod.YEARLY);
        var tenantId = approved.Tenant.TenantId;
        await Pay(factory, Payment(tenantId, approved.Subscription.SubscriptionId));
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default);
        await Post<TenantActivationResult>(admin, $"/api/admin/tenants/{tenantId}/complete-provisioning", null, HttpStatusCode.OK);
        using var tenant = factory.CreateAuthenticatedClient(tenantId: tenantId, role: "ASSOCIATION_ADMIN");
        var original = (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{tenantId}/subscriptions/current", Json))!;
        var feature = await Post<FeatureDefinitionResponse>(admin, "/api/admin/platform/features",
            new CreateFeatureDefinitionRequest("REPORT_EXPORT", "Xuất báo cáo", null, CatalogStatus.ACTIVE), HttpStatusCode.Created);
        var quota = await Post<QuotaDefinitionResponse>(admin, "/api/admin/platform/quotas",
            new CreateQuotaDefinitionRequest("ACTIVE_MEMBERS", "Số hội viên", "hội viên", null), HttpStatusCode.Created);
        var newPlan = await Post<PlatformPlanResponse>(admin, "/api/admin/platform/plans",
            new CreatePlatformPlanRequest("IMMEDIATE_MONTHLY", "Gói tháng", null, CatalogStatus.ACTIVE), HttpStatusCode.Created);
        var targetPlanId = operation == SubscriptionOperation.RENEW ? original.PlanVersion.PlanId : newPlan.PlanId;
        Guid nextId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var version = BizConnect.PlatformTenant.Domain.Entities.PlanVersion.Create(targetPlanId,
                operation == SubscriptionOperation.RENEW ? 2 : 1, 3000, BillingPeriod.MONTHLY, Now, null, Now,
                [feature.FeatureId], [(quota.QuotaId, 200m)]);
            var next = BizConnect.PlatformTenant.Domain.Entities.TenantSubscription.CreateNext(tenantId, version.PlanVersionId,
                BillingPeriod.MONTHLY, original.EndsAt, Now, operation);
            nextId = next.SubscriptionId;
            var source = SubscriptionInvoiceRequest.Create(next, version, Now);
            using var document = JsonDocument.Parse(source.Payload);
            var legacyPayload = document.RootElement.EnumerateObject().Where(p => p.Name != "activateImmediately")
                .ToDictionary(p => p.Name, p => p.Value.Clone());
            var legacySource = BizConnect.PlatformTenant.Domain.Entities.OutboxMessage.Create(source.EventId,
                source.EventType, source.AggregateType, source.AggregateId, source.PayloadVersion, JsonSerializer.Serialize(legacyPayload), source.OccurredAt);
            db.AddRange(version, next, legacySource);
            await db.SaveChangesAsync();
        }
        var path = $"/api/tenants/{tenantId}/subscriptions/{nextId}/activate-now";
        Assert.Equal(HttpStatusCode.BadRequest, (await tenant.PostAsJsonAsync(path, new ActivateSubscriptionNowRequest(), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await tenant.PostAsJsonAsync(path, new ActivateSubscriptionNowRequest(true), Json)).StatusCode);
        var paid = Payment(tenantId, nextId);
        Assert.Equal("PENDING_PAYMENT", (await Pay(factory, paid)).SubscriptionStatus);
        Assert.Equal(0, await Transition(factory));
        Assert.Equal(original.SubscriptionId, (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{tenantId}/subscriptions/current", Json))!.SubscriptionId);
        Assert.False((await tenant.GetFromJsonAsync<EffectiveEntitlementsResponse>($"/api/tenants/{tenantId}/entitlements", Json))!.Features.Single(f => f.FeatureId == feature.FeatureId).IsEnabled);
        Assert.Equal(HttpStatusCode.BadRequest, (await tenant.PostAsJsonAsync(path, new ActivateSubscriptionNowRequest(), Json)).StatusCode);
        using var wrongTenant = factory.CreateAuthenticatedClient(tenantId: Guid.NewGuid(), role: "ASSOCIATION_ADMIN");
        Assert.Equal(HttpStatusCode.Forbidden, (await wrongTenant.PostAsJsonAsync(path, new ActivateSubscriptionNowRequest(true), Json)).StatusCode);
        var activatedAt = Now.AddDays(2);
        factory.Clock.SetUtcNow(activatedAt);
        var activated = await Post<SubscriptionResponse>(tenant, path, new ActivateSubscriptionNowRequest(true), HttpStatusCode.OK);
        Assert.Equal(TenantSubscriptionStatus.ACTIVE, activated.Status);
        Assert.Equal(activatedAt, activated.StartsAt);
        Assert.Equal(BizConnect.PlatformTenant.Domain.Entities.TenantSubscription.CalculateEndsAt(activatedAt, BillingPeriod.MONTHLY), activated.EndsAt);
        Assert.Equal(paid.InvoiceId, activated.BillingInvoiceId);
        Assert.Equal(operation, activated.Operation);
        Assert.Equal(activated.SubscriptionId, (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{tenantId}/subscriptions/current", Json))!.SubscriptionId);
        await AssertOperationRoundtrip(factory, tenant, tenantId, activated.SubscriptionId, operation);
        Assert.True((await tenant.GetFromJsonAsync<EffectiveEntitlementsResponse>($"/api/tenants/{tenantId}/entitlements", Json))!.Features.Single(f => f.FeatureId == feature.FeatureId).IsEnabled);
        Assert.Equal(200m, (await tenant.GetFromJsonAsync<EffectiveQuotasResponse>($"/api/tenants/{tenantId}/quotas", Json))!.Quotas.Single(q => q.QuotaId == quota.QuotaId).LimitValue);
        var old = (await tenant.GetFromJsonAsync<SubscriptionResponse>($"/api/tenants/{tenantId}/subscriptions/{original.SubscriptionId}", Json))!;
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, old.Status); Assert.Equal(activatedAt, old.CancelledAt);
        Assert.Equal(original.EndsAt, old.EndsAt);
        factory.Clock.SetUtcNow(activatedAt.AddDays(1));
        var replay = await Post<SubscriptionResponse>(tenant, path, new ActivateSubscriptionNowRequest(true), HttpStatusCode.OK);
        Assert.Equal(activated.StartsAt, replay.StartsAt); Assert.Equal(activated.EndsAt, replay.EndsAt);
        Assert.True((await Pay(factory, paid)).WasDuplicateEvent);
        Assert.True((await Pay(factory, paid with { EventId = Guid.NewGuid() })).WasAlreadyHandled);
        Assert.Equal(0, await Transition(factory));
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(2, await verify.TenantSubscriptions.CountAsync());
        Assert.Equal(1, await verify.OutboxMessages.CountAsync(m => m.AggregateId == nextId && m.EventType == SubscriptionInvoiceRequest.EventType));
        var invoiceSource = await verify.OutboxMessages.SingleAsync(m => m.AggregateId == nextId && m.EventType == SubscriptionInvoiceRequest.EventType);
        var originalPurchase = JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(invoiceSource.Payload, Json)!;
        Assert.Equal(original.EndsAt, originalPurchase.StartsAt);
        Assert.Equal(operation.ToString(), originalPurchase.Operation);
        // The old annual contract end stays in history, but must not make renewal select that old plan.
        factory.Clock.SetUtcNow(original.EndsAt.AddDays(1));
        Assert.Equal(1, await Transition(factory));
        var renewal = await Post<SubscriptionChangeResponse>(tenant, $"/api/tenants/{tenantId}/subscriptions/renew",
            new RenewSubscriptionRequest(activated.PlanVersion.PlanVersionId, activated.SubscriptionId), HttpStatusCode.Created);
        Assert.Equal(targetPlanId, renewal.Subscription.PlanVersion.PlanId);
    }
    [PostgreSqlFact]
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
        var request = new RenewSubscriptionRequest(approved.Subscription.PlanVersionId, approved.Subscription.SubscriptionId);
        var route = $"/api/tenants/{id}/subscriptions/renew";
        var pending = await Post<SubscriptionChangeResponse>(tenant, route, request, HttpStatusCode.Created);
        var cancelled = await Post<SubscriptionResponse>(tenant, $"/api/tenants/{id}/subscriptions/{pending.Subscription.SubscriptionId}/cancel", null, HttpStatusCode.OK);
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, cancelled.Status);
        Assert.NotNull(cancelled.CancelledAt);
        Assert.Equal(pending.Subscription.StartsAt, cancelled.StartsAt);
        await Assert.ThrowsAsync<ConflictException>(() => Pay(factory, Payment(id, cancelled.SubscriptionId)));
        var replacement = await Post<SubscriptionChangeResponse>(tenant, route, request, HttpStatusCode.Created);
        Assert.NotEqual(cancelled.SubscriptionId, replacement.Subscription.SubscriptionId);
        await Post<SubscriptionResponse>(tenant, $"/api/tenants/{id}/subscriptions/{replacement.Subscription.SubscriptionId}/cancel", null, HttpStatusCode.OK);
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
