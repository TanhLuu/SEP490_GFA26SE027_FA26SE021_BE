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
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class AssociationRegistrationApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static readonly DateTimeOffset Now =
        new(2027, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private static void ConfigureAccountEligibility(PlatformTenantWebApplicationFactory factory, string scenario)
    {
        factory.IamAccount.Resolve = accountId =>
        {
            var eligible = new IamAccountStatusResult(accountId, true, true, true, true, true);
            return scenario switch
            {
                "unavailable" => eligible with { VerificationAvailable = false },
                "missing" => eligible with { Exists = false },
                "unverified" => eligible with { IsVerified = false },
                "inactive" => eligible with { IsActive = false },
                "unusable" => eligible with { IsUsable = false },
                "mismatch" => eligible with { AccountId = Guid.NewGuid() },
                "dependency-error" => throw new ServiceUnavailableException("IAM_INTERNAL_DIAGNOSTIC_SENTINEL"),
                "unexpected-error" => throw new InvalidOperationException("IAM_INTERNAL_DIAGNOSTIC_SENTINEL"),
                _ => throw new ArgumentOutOfRangeException(nameof(scenario))
            };
        };
    }

    private static async Task AssertEligibilityProblemAsync(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(body);
        Assert.Equal((int)expectedStatus, problem.RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain("IAM_INTERNAL_DIAGNOSTIC_SENTINEL", body);
        Assert.DoesNotContain("stackTrace", body, StringComparison.OrdinalIgnoreCase);
        if (expectedStatus == HttpStatusCode.InternalServerError)
        {
            Assert.Equal("The server could not complete the request.", problem.RootElement.GetProperty("detail").GetString());
        }
    }

    [Fact]
    [Trait("Category", "Critical")]
    public async Task Approve_CreatesPendingTenantAtomicallyAndRetryIsIdempotent()
    {
        await using var factory = CreateFactory();
        factory.Clock.SetUtcNow(Now);
        var applicantId = Guid.NewGuid();
        using var applicant = factory.CreateAuthenticatedClient(accountId: applicantId);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var normalUser = factory.CreateAuthenticatedClient();
        using var unauthenticated = factory.CreateClient();
        var version = await CreateCurrentPlanVersionAsync(admin, "APPROVAL_SUCCESS", Now);
        var registration = await CreateDraftAsync(applicant, version.PlanVersionId);
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            applicant,
            $"/api/association-registrations/{registration.AssociationRegistrationId}/submit",
            body: null);
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/start-review",
            body: null);

        using var forbiddenApproval = await normalUser.PostAsync(
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/approve",
            content: null);
        using var unauthorizedApproval = await unauthenticated.PostAsync(
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/approve",
            content: null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenApproval.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedApproval.StatusCode);

        factory.Clock.SetUtcNow(Now.AddMinutes(1));
        var approved = await PostAndReadAsync<AssociationRegistrationApprovalResponse>(
            admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/approve",
            body: null);

        Assert.Equal(AssociationRegistrationStatus.APPROVED, approved.RegistrationStatus);
        Assert.Equal(TenantStatus.PENDING, approved.Tenant.Status);
        Assert.NotEqual(Guid.Empty, approved.Tenant.TenantId);
        Assert.Equal("Asia/Ho_Chi_Minh", approved.Tenant.Timezone);
        Assert.Equal("vi-VN", approved.Tenant.Locale);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, approved.Subscription.Status);
        Assert.Null(approved.Subscription.BillingInvoiceId);
        Assert.False(approved.Subscription.AutoRenew);
        Assert.Equal(Now.AddMinutes(1).AddMonths(1), approved.Subscription.EndsAt);

        Guid prepareId;
        await using (var approvalScope = factory.Services.CreateAsyncScope())
        {
            var db = approvalScope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var messages = await db.OutboxMessages.ToArrayAsync();
            Assert.Equal(2, messages.Length);
            Assert.Single(messages, message => message.EventType == SubscriptionInvoiceRequest.EventType);
            var prepare = Assert.Single(messages, message => message.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested);
            prepareId = prepare.EventId;
            Assert.Equal(OutboxMessageStatus.PENDING, prepare.Status);
            Assert.Equal(Now.AddMinutes(1), prepare.OccurredAt);
            Assert.Equal(1, prepare.PayloadVersion);
            var payload = JsonSerializer.Deserialize<AssociationAdminAccessCommand>(prepare.Payload, JsonOptions)!;
            Assert.Equal(applicantId, payload.AccountId);
            Assert.Equal(approved.Tenant.TenantId, payload.TenantId);
            Assert.Equal(prepare.EventId, payload.CommandId);
            Assert.DoesNotContain(messages, message => message.EventType == IntegrationEventTypes.AssociationAdminAccessActivationRequested);
        }
        Assert.Equal(0, factory.IamTenantAccess.PrepareCallCount);
        Assert.Equal(0, factory.IamTenantAccess.ActivateCallCount);

        var retry = await PostAndReadAsync<AssociationRegistrationApprovalResponse>(
            admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/approve",
            body: null);
        Assert.Equal(approved.Tenant.TenantId, retry.Tenant.TenantId);
        Assert.Equal(approved.Subscription.SubscriptionId, retry.Subscription.SubscriptionId);

        var registrationAfterApproval = await applicant.GetFromJsonAsync<AssociationRegistrationResponse>(
            $"/api/association-registrations/{registration.AssociationRegistrationId}",
            JsonOptions);
        Assert.Equal(approved.Tenant.TenantId, registrationAfterApproval!.ApprovedTenantId);
        Assert.Contains(
            registrationAfterApproval.History,
            history => history.FromStatus == AssociationRegistrationStatus.UNDER_REVIEW
                && history.ToStatus == AssociationRegistrationStatus.APPROVED);

        var tenantPage = await admin.GetFromJsonAsync<PagedResponse<TenantSummaryResponse>>(
            "/api/admin/tenants?status=PENDING&page=1&pageSize=10",
            JsonOptions);
        Assert.Equal(approved.Tenant.TenantId, Assert.Single(tenantPage!.Items).TenantId);
        var detail = await admin.GetFromJsonAsync<TenantDetailResponse>(
            $"/api/admin/tenants/{approved.Tenant.TenantId}",
            JsonOptions);
        Assert.Equal(registration.AssociationRegistrationId, detail!.SourceAssociationRegistrationId);
        Assert.Equal("Example Association", detail.Profile!.DisplayName);
        Assert.Null(detail.Branding);
        var tenantHistory = Assert.Single(detail.StatusHistory);
        Assert.Null(tenantHistory.FromStatus);
        Assert.Equal(TenantStatus.PENDING, tenantHistory.ToStatus);

        using var forbiddenList = await normalUser.GetAsync("/api/admin/tenants");
        using var unauthorizedList = await unauthenticated.GetAsync("/api/admin/tenants");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenList.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedList.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(1, await dbContext.Tenants.CountAsync());
        Assert.Equal(1, await dbContext.TenantProfiles.CountAsync());
        Assert.Equal(1, await dbContext.TenantSubscriptions.CountAsync());
        Assert.Equal(1, await dbContext.TenantStatusHistory.CountAsync());
        Assert.Equal(0, await dbContext.TenantBranding.CountAsync());
        Assert.Equal(0, await dbContext.TenantSettings.CountAsync());
        Assert.Equal(2, await dbContext.OutboxMessages.CountAsync());
        Assert.Equal(prepareId, (await dbContext.OutboxMessages.SingleAsync(
            message => message.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested)).EventId);
        Assert.Equal(1, await dbContext.AssociationRegistrationHistory.CountAsync(
            history => history.ToStatus == AssociationRegistrationStatus.APPROVED));
    }

    private sealed class FailApprovalBeforeCommit : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Domain.Entities.OutboxMessage>().Any(entry =>
                entry.Entity.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested))
            {
                throw new InvalidOperationException("Injected failure after writes, before approval commit.");
            }
            return ValueTask.FromResult(result);
        }
    }

    private static PlatformTenantWebApplicationFactory CreateFactory() => new(useRelationalDatabase: true);

    private static async Task<AssociationRegistrationResponse> CreateDraftAsync(
        HttpClient client,
        Guid? requestedPlanVersionId)
    {
        using var response = await PostAsync(
            client,
            "/api/association-registrations",
            NewCreateRequest(requestedPlanVersionId));
        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            await response.Content.ReadAsStringAsync());
        return await ReadAsync<AssociationRegistrationResponse>(response);
    }

    private static CreateAssociationRegistrationRequest NewCreateRequest(Guid? planVersionId) =>
        new(
            "Example Association",
            "EXAMPLE",
            "contact@example.com",
            "+84 900 000 000",
            "Ho Chi Minh City",
            "Nguyen Van A",
            "representative@example.com",
            planVersionId);

    private static UpdateAssociationRegistrationRequest NewUpdateRequest(
        Guid planVersionId,
        string legalName) =>
        new(
            legalName,
            "UPDATED",
            "updated@example.com",
            "+84 911 111 111",
            "Ha Noi",
            "Nguyen Van B",
            "updated.rep@example.com",
            planVersionId);

    private static async Task<AssociationRegistrationDocumentResponse> AddDocumentAsync(
        HttpClient client,
        Guid registrationId,
        string documentType,
        string fileName)
    {
        using var response = await PostAsync(
            client,
            $"/api/association-registrations/{registrationId}/documents",
            new AddAssociationRegistrationDocumentRequest(
                documentType,
                fileName,
                $"registrations/{registrationId}/{fileName}",
                "application/pdf",
                "sha256:test"));
        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            await response.Content.ReadAsStringAsync());
        return await ReadAsync<AssociationRegistrationDocumentResponse>(response);
    }

    private static async Task<PlanVersionResponse> CreateCurrentPlanVersionAsync(
        HttpClient admin,
        string code,
        DateTimeOffset now)
    {
        var (_, version) = await CreatePlanVersionAsync(
            admin,
            code,
            now.AddDays(-1),
            null);
        return version;
    }

    private static async Task<(PlatformPlanResponse Plan, PlanVersionResponse Version)>
        CreatePlanVersionAsync(
            HttpClient admin,
            string code,
            DateTimeOffset effectiveFrom,
            DateTimeOffset? effectiveTo)
    {
        using var planResponse = await PostAsync(
            admin,
            "/api/admin/platform/plans",
            new CreatePlatformPlanRequest(
                code,
                $"{code} name",
                null,
                CatalogStatus.ACTIVE));
        var plan = await ReadAsync<PlatformPlanResponse>(planResponse);
        using var versionResponse = await PostAsync(
            admin,
            $"/api/admin/platform/plans/{plan.PlanId}/versions",
            new CreatePlanVersionRequest
            {
                VersionNo = 1,
                PriceAmount = 500000m,
                Currency = "VND",
                BillingPeriod = BillingPeriod.MONTHLY,
                EffectiveFrom = effectiveFrom,
                EffectiveTo = effectiveTo,
                Features = [],
                Quotas = []
            });
        Assert.Equal(HttpStatusCode.Created, versionResponse.StatusCode);
        return (plan, await ReadAsync<PlanVersionResponse>(versionResponse));
    }

    private static Task<HttpResponseMessage> PostAsync<T>(
        HttpClient client,
        string route,
        T body) =>
        client.PostAsync(route, JsonContent.Create(body, options: JsonOptions));

    private static Task<HttpResponseMessage> PutAsync<T>(
        HttpClient client,
        string route,
        T body) =>
        client.PutAsync(route, JsonContent.Create(body, options: JsonOptions));

    private static async Task<T> PostAndReadAsync<T>(
        HttpClient client,
        string route,
        object? body)
    {
        using var response = body is null
            ? await client.PostAsync(route, content: null)
            : await client.PostAsync(route, JsonContent.Create(body, options: JsonOptions));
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
