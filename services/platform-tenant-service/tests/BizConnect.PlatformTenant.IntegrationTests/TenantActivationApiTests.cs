using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class TenantActivationApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static readonly DateTimeOffset ApprovalTime =
        new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Category", "Critical")]
    public async Task TrustedPaymentAndProvisioning_ActivateTenantAndScopedWorkspaceSafely()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(
            useRelationalDatabase: true);
        factory.Clock.SetUtcNow(ApprovalTime);
        var applicantId = Guid.NewGuid();
        using var applicant = factory.CreateAuthenticatedClient(accountId: applicantId);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var approved = await CreateApprovedTenantAsync(applicant, admin);
        var tenantId = approved.Tenant.TenantId;
        var subscriptionId = approved.Subscription.SubscriptionId;
        Assert.Equal(TenantStatus.PENDING, approved.Tenant.Status);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, approved.Subscription.Status);

        Guid prepareId;
        await using (var approvalScope = factory.Services.CreateAsyncScope())
        {
            var approvalDb = approvalScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            prepareId = (await approvalDb.OutboxMessages.SingleAsync(message =>
                message.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested)).EventId;
        }

        using var inactiveTenantAdmin = factory.CreateAuthenticatedClient(
            accountId: applicantId,
            tenantId: tenantId,
            role: "ASSOCIATION_ADMIN");
        using var inactiveMutation = await inactiveTenantAdmin.PutAsJsonAsync(
            $"/api/tenants/{tenantId}/profile",
            NewProfileRequest("Too Early"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, inactiveMutation.StatusCode);

        var eventId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var verifiedAt = ApprovalTime.AddDays(2);
        factory.Clock.SetUtcNow(verifiedAt);
        var payment = new PlatformSubscriptionPaymentVerified(
            eventId,
            invoiceId,
            tenantId,
            subscriptionId,
            verifiedAt,
            verifiedAt,
            "PAY-2027-0001");
        VerifiedPaymentResult paymentResult;
        await using (var paymentScope = factory.Services.CreateAsyncScope())
        {
            paymentResult = await paymentScope.ServiceProvider
                .GetRequiredService<IPlatformSubscriptionPaymentHandler>()
                .HandleAsync(payment, CancellationToken.None);
        }

        Assert.Equal("PROVISIONING", paymentResult.TenantStatus);
        Assert.Equal("PENDING_PAYMENT", paymentResult.SubscriptionStatus);
        Assert.Equal(invoiceId, paymentResult.BillingInvoiceId);
        Assert.False(paymentResult.WasDuplicateEvent);

        await using (var duplicateScope = factory.Services.CreateAsyncScope())
        {
            var duplicate = await duplicateScope.ServiceProvider
                .GetRequiredService<IPlatformSubscriptionPaymentHandler>()
                .HandleAsync(payment, CancellationToken.None);
            Assert.True(duplicate.WasDuplicateEvent);
            Assert.True(duplicate.WasAlreadyHandled);
            var duplicateDb = duplicateScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var prepare = await duplicateDb.OutboxMessages.SingleAsync(message =>
                message.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested);
            Assert.Equal(prepareId, prepare.EventId);
            Assert.Equal(OutboxMessageStatus.PENDING, prepare.Status);
        }

        await using (var conflictingScope = factory.Services.CreateAsyncScope())
        {
            var conflictingPayment = payment with
            {
                EventId = Guid.NewGuid(),
                InvoiceId = Guid.NewGuid(),
                PaymentReference = "PAY-2027-OTHER"
            };
            await Assert.ThrowsAsync<ConflictException>(() => conflictingScope.ServiceProvider
                .GetRequiredService<IPlatformSubscriptionPaymentHandler>()
                .HandleAsync(conflictingPayment, CancellationToken.None));
        }

        using var tooEarlyCompletion = await admin.PostAsync(
            $"/api/admin/tenants/{tenantId}/complete-provisioning",
            content: null);
        Assert.Equal(HttpStatusCode.Conflict, tooEarlyCompletion.StatusCode);

        factory.IamTenantAccess.Available = false;
        await using (var unavailableScope = factory.Services.CreateAsyncScope())
        {
            var dispatch = await unavailableScope.ServiceProvider
                .GetRequiredService<IOutboxDispatcher>()
                .DispatchDueAsync(CancellationToken.None);
            Assert.Equal(1, dispatch.Failed);
            var unavailableDb = unavailableScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var prepare = await unavailableDb.OutboxMessages.SingleAsync(message => message.EventId == prepareId);
            Assert.Equal(OutboxMessageStatus.FAILED, prepare.Status);
            Assert.Equal(verifiedAt.AddSeconds(5), prepare.NextAttemptAt);
            Assert.Equal(1, prepare.RetryCount);
        }

        using var failedPreparationCompletion = await admin.PostAsync(
            $"/api/admin/tenants/{tenantId}/complete-provisioning", null);
        Assert.Equal(HttpStatusCode.Conflict, failedPreparationCompletion.StatusCode);

        await AssertProvisioningStateAsync(factory, tenantId, subscriptionId, invoiceId);

        factory.IamTenantAccess.Available = true;
        factory.Clock.SetUtcNow(verifiedAt.AddSeconds(6));
        await using (var retryScope = factory.Services.CreateAsyncScope())
        {
            var dispatch = await retryScope.ServiceProvider
                .GetRequiredService<IOutboxDispatcher>()
                .DispatchDueAsync(CancellationToken.None);
            Assert.Equal(1, dispatch.Published);
        }
        Assert.Equal(1, factory.IamTenantAccess.PrepareCallCount);

        var activatedAt = ApprovalTime.AddDays(4);
        factory.Clock.SetUtcNow(activatedAt);
        var activation = await PostAndReadAsync<TenantActivationResult>(
            admin,
            $"/api/admin/tenants/{tenantId}/complete-provisioning");
        Assert.Equal("ACTIVE", activation.TenantStatus);
        Assert.Equal("ACTIVE", activation.SubscriptionStatus);
        Assert.Equal(activatedAt, activation.StartsAt);
        Assert.Equal(activatedAt.AddMonths(1), activation.EndsAt);
        Assert.Equal(activatedAt, activation.ProvisionedAt);
        Assert.Equal(activatedAt, activation.ActivatedAt);
        Assert.False(activation.WasAlreadyActive);

        var duplicateActivation = await PostAndReadAsync<TenantActivationResult>(
            admin,
            $"/api/admin/tenants/{tenantId}/complete-provisioning");
        Assert.True(duplicateActivation.WasAlreadyActive);
        Assert.Equal(activatedAt, duplicateActivation.StartsAt);
        Assert.Equal(activatedAt.AddMonths(1), duplicateActivation.EndsAt);

        await using (var activationDispatchScope = factory.Services.CreateAsyncScope())
        {
            var dispatcher = activationDispatchScope.ServiceProvider
                .GetRequiredService<IOutboxDispatcher>();
            Assert.Equal(1, (await dispatcher.DispatchDueAsync(CancellationToken.None)).Published);
            Assert.Equal(0, (await dispatcher.DispatchDueAsync(CancellationToken.None)).Attempted);
        }
        Assert.Equal(1, factory.IamTenantAccess.ActivateCallCount);

        using var tenantAdmin = factory.CreateAuthenticatedClient(
            accountId: applicantId,
            tenantId: tenantId,
            role: "ASSOCIATION_ADMIN");
        using var wrongTenantAdmin = factory.CreateAuthenticatedClient(
            tenantId: Guid.NewGuid(),
            role: "ASSOCIATION_ADMIN");
        using var wrongTenantUpdate = await wrongTenantAdmin.PutAsJsonAsync(
            $"/api/tenants/{tenantId}/profile",
            NewProfileRequest("Forbidden"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, wrongTenantUpdate.StatusCode);

        using var profileUpdate = await tenantAdmin.PutAsJsonAsync(
            $"/api/tenants/{tenantId}/profile",
            NewProfileRequest("Activated Association"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, profileUpdate.StatusCode);
        var profile = await ReadAsync<TenantProfileResponse>(profileUpdate);
        Assert.Equal("Activated Association", profile.DisplayName);

        var brandingRequest = new UpdateTenantBrandingRequest(
            "tenant/logo.png",
            "tenant/favicon.ico",
            "#112233",
            "#445566");
        using var brandingUpdate = await tenantAdmin.PutAsJsonAsync(
            $"/api/tenants/{tenantId}/branding",
            brandingRequest,
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, brandingUpdate.StatusCode);
        var branding = await tenantAdmin.GetFromJsonAsync<TenantBrandingResponse>(
            $"/api/tenants/{tenantId}/branding",
            JsonOptions);
        Assert.Equal("tenant/logo.png", branding!.LogoObjectKey);

        using var settingUpdate = await tenantAdmin.PutAsJsonAsync(
            $"/api/tenants/{tenantId}/settings/notifications.enabled",
            new UpsertTenantSettingRequest("true", TenantSettingValueType.BOOLEAN),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, settingUpdate.StatusCode);
        var settings = await tenantAdmin.GetFromJsonAsync<TenantSettingResponse[]>(
            $"/api/tenants/{tenantId}/settings",
            JsonOptions);
        Assert.Equal("true", Assert.Single(settings!).SettingValue);

        await using var verificationScope = factory.Services.CreateAsyncScope();
        var db = verificationScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var historyRows = await db.TenantStatusHistory
            .Where(item => item.TenantId == tenantId)
            .ToArrayAsync();
        var history = historyRows.OrderBy(item => item.ChangedAt).ToArray();
        Assert.Equal(
            new[] { TenantStatus.PENDING, TenantStatus.PROVISIONING, TenantStatus.ACTIVE },
            history.Select(item => item.ToStatus));
        Assert.Equal(2, await db.InboxMessages.CountAsync());
        Assert.Equal(3, await db.OutboxMessages.CountAsync());
        Assert.Equal(
            1,
            await db.InboxMessages.CountAsync(
                item => item.Status == InboxMessageStatus.PROCESSED));
        Assert.Equal(
            1,
            await db.InboxMessages.CountAsync(
                item => item.Status == InboxMessageStatus.FAILED));
        Assert.All(
            await db.OutboxMessages.Where(message => message.EventType != SubscriptionInvoiceRequest.EventType).ToArrayAsync(),
            message => Assert.Equal(OutboxMessageStatus.PUBLISHED, message.Status));
        var invoiceRequest = await db.OutboxMessages.SingleAsync(message => message.EventType == SubscriptionInvoiceRequest.EventType);
        Assert.Equal(OutboxMessageStatus.PENDING, invoiceRequest.Status);
        Assert.Equal(0, invoiceRequest.RetryCount);
        Assert.Equal(1, await db.TenantBranding.CountAsync());
        Assert.Equal(1, await db.TenantSettings.CountAsync());
    }

    [Theory]
    [InlineData("ROLE_ALREADY_ASSIGNED")]
    [InlineData("FUTURE_UNDOCUMENTED_CODE")]
    public async Task PrepareBusinessRejection_IsTerminalAndBlocksProvisioning(string errorCode)
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        factory.Clock.SetUtcNow(ApprovalTime);
        using var applicant = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        factory.IamTenantAccess.RejectionCode = errorCode;
        // Approval remains local and succeeds even though the later IAM call will reject.
        var approved = await CreateApprovedTenantAsync(applicant, admin);
        var tenantId = approved.Tenant.TenantId;
        Guid prepareId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            Assert.Equal(1, (await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>()
                .DispatchDueAsync(default)).Failed);
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var prepare = await db.OutboxMessages.SingleAsync(message =>
                message.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested);
            prepareId = prepare.EventId;
            Assert.Equal(OutboxMessageStatus.FAILED, prepare.Status);
            Assert.Null(prepare.NextAttemptAt);
            Assert.Null(prepare.PublishedAt);
            Assert.Equal(1, prepare.RetryCount);
            Assert.Contains(errorCode, prepare.LastError);
            Assert.Equal(TenantStatus.PENDING, (await db.Tenants.SingleAsync()).Status);
        }

        var retry = await PostAndReadAsync<AssociationRegistrationApprovalResponse>(admin,
            $"/api/admin/association-registrations/{approved.AssociationRegistrationId}/approve");
        Assert.Equal(tenantId, retry.Tenant.TenantId);
        var payment = new PlatformSubscriptionPaymentVerified(Guid.NewGuid(), Guid.NewGuid(), tenantId,
            approved.Subscription.SubscriptionId, ApprovalTime, ApprovalTime, "TERMINAL_PREPARE_PAYMENT");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var paid = await scope.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>()
                .HandleAsync(payment, default);
            Assert.Equal("PROVISIONING", paid.TenantStatus);
        }

        factory.IamTenantAccess.RejectionCode = null;
        factory.Clock.SetUtcNow(ApprovalTime.AddDays(1));
        // Fresh dispatcher/DbContext: terminal state survives process-local state and configuration changes.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            Assert.Equal(0, (await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>()
                .DispatchDueAsync(default)).Attempted);
            Assert.Empty(await scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>()
                .ClaimDueAsync(ApprovalTime.AddYears(1), 20, 100, TimeSpan.FromSeconds(30), default));
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var prepare = await db.OutboxMessages.SingleAsync(message =>
                message.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested);
            Assert.Equal(prepareId, prepare.EventId);
            Assert.Equal(1, prepare.RetryCount);
            Assert.Equal(2, await db.OutboxMessages.CountAsync());
            Assert.Equal(AssociationRegistrationStatus.APPROVED, (await db.AssociationRegistrations.SingleAsync()).Status);
        }
        using var completion = await admin.PostAsync($"/api/admin/tenants/{tenantId}/complete-provisioning", null);
        Assert.Equal(HttpStatusCode.Conflict, completion.StatusCode);
        await AssertProvisioningStateAsync(factory, tenantId, approved.Subscription.SubscriptionId, payment.InvoiceId);
        Assert.Equal(0, factory.IamTenantAccess.ActivateCallCount);
    }

    [Fact]
    public async Task LegacyApprovalWithoutPrepare_IsNotSilentlyBackfilledByApprovalOrPayment()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        factory.Clock.SetUtcNow(ApprovalTime);
        using var applicant = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var approved = await CreateApprovedTenantAsync(applicant, admin);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            // Simulate only old approved data in this isolated in-memory test database.
            db.OutboxMessages.Remove(await db.OutboxMessages.SingleAsync(message =>
                message.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested));
            await db.SaveChangesAsync();
        }
        await PostAndReadAsync<AssociationRegistrationApprovalResponse>(admin,
            $"/api/admin/association-registrations/{approved.AssociationRegistrationId}/approve");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IPlatformSubscriptionPaymentHandler>()
                .HandleAsync(new PlatformSubscriptionPaymentVerified(Guid.NewGuid(), Guid.NewGuid(), approved.Tenant.TenantId,
                    approved.Subscription.SubscriptionId, ApprovalTime, ApprovalTime, null), default);
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            Assert.False(await db.OutboxMessages.AnyAsync(message =>
                message.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested));
        }
        using var completion = await admin.PostAsync(
            $"/api/admin/tenants/{approved.Tenant.TenantId}/complete-provisioning", null);
        Assert.Equal(HttpStatusCode.Conflict, completion.StatusCode);
    }

    private static async Task AssertProvisioningStateAsync(
        PlatformTenantWebApplicationFactory factory,
        Guid tenantId,
        Guid subscriptionId,
        Guid invoiceId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var tenant = await db.Tenants.SingleAsync(item => item.TenantId == tenantId);
        var subscription = await db.TenantSubscriptions.SingleAsync(
            item => item.SubscriptionId == subscriptionId);
        Assert.Equal(TenantStatus.PROVISIONING, tenant.Status);
        Assert.Null(tenant.ActivatedAt);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, subscription.Status);
        Assert.Equal(invoiceId, subscription.BillingInvoiceId);
    }

    internal static async Task<AssociationRegistrationApprovalResponse> CreateApprovedTenantAsync(
        HttpClient applicant,
        HttpClient admin)
    {
        var plan = await PostAndReadCreatedAsync<PlatformPlanResponse>(
            admin,
            "/api/admin/platform/plans",
            new CreatePlatformPlanRequest(
                "ACTIVATION_FLOW",
                "Activation Flow",
                null,
                CatalogStatus.ACTIVE));
        var version = await PostAndReadCreatedAsync<PlanVersionResponse>(
            admin,
            $"/api/admin/platform/plans/{plan.PlanId}/versions",
            new CreatePlanVersionRequest
            {
                VersionNo = 1,
                PriceAmount = 500000m,
                Currency = "VND",
                BillingPeriod = BillingPeriod.MONTHLY,
                EffectiveFrom = ApprovalTime.AddDays(-1),
                Features = [],
                Quotas = []
            });
        var registration = await PostAndReadCreatedAsync<AssociationRegistrationResponse>(
            applicant,
            "/api/association-registrations",
            new CreateAssociationRegistrationRequest(
                "Activation Association",
                "ACTIVATION",
                "contact@example.com",
                "+84 900 000 000",
                "Ho Chi Minh City",
                "Nguyen Van A",
                "representative@example.com",
                version.PlanVersionId));
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            applicant,
            $"/api/association-registrations/{registration.AssociationRegistrationId}/submit");
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/start-review");
        return await PostAndReadAsync<AssociationRegistrationApprovalResponse>(
            admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/approve");
    }

    private static UpdateTenantProfileRequest NewProfileRequest(string displayName) =>
        new(
            displayName,
            "ACTIVE",
            "Description",
            "https://example.com",
            "contact@example.com",
            "+84 900 000 000",
            "Ho Chi Minh City");

    private static async Task<T> PostAndReadCreatedAsync<T>(
        HttpClient client,
        string route,
        object body)
    {
        using var response = await client.PostAsJsonAsync(route, body, JsonOptions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<T>(response);
    }

    private static async Task<T> PostAndReadAsync<T>(HttpClient client, string route)
    {
        using var response = await client.PostAsync(route, content: null);
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            await response.Content.ReadAsStringAsync());
        return await ReadAsync<T>(response);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(JsonOptions)
        ?? throw new InvalidOperationException("Response body was empty.");

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(
            namingPolicy: null,
            allowIntegerValues: false));
        return options;
    }
}
