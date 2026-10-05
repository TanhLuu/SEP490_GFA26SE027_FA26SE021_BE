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

    [Fact]
    public async Task CreateDraft_WithVerifiedAccount_ReturnsCreated()
    {
        await using var factory = CreateFactory();
        var accountId = Guid.NewGuid();
        using var applicant = factory.CreateAuthenticatedClient(accountId: accountId);

        var draft = await CreateDraftAsync(applicant, null);

        Assert.Equal(accountId, draft.SubmittedByAccountId);
        Assert.Equal(AssociationRegistrationStatus.DRAFT, draft.Status);
    }

    [Theory]
    [InlineData("unavailable", HttpStatusCode.ServiceUnavailable)]
    [InlineData("dependency-error", HttpStatusCode.ServiceUnavailable)]
    [InlineData("missing", HttpStatusCode.Forbidden)]
    [InlineData("unverified", HttpStatusCode.Forbidden)]
    [InlineData("inactive", HttpStatusCode.Forbidden)]
    [InlineData("unusable", HttpStatusCode.Forbidden)]
    [InlineData("mismatch", HttpStatusCode.Forbidden)]
    [InlineData("unexpected-error", HttpStatusCode.InternalServerError)]
    public async Task CreateDraft_WhenEligibilityFails_ReturnsProblemWithoutPersisting(
        string scenario, HttpStatusCode expectedStatus)
    {
        await using var factory = CreateFactory();
        using var applicant = factory.CreateAuthenticatedClient();
        ConfigureAccountEligibility(factory, scenario);

        using var response = await PostAsync(applicant, "/api/association-registrations", NewCreateRequest(null));

        await AssertEligibilityProblemAsync(response, expectedStatus);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.Equal(0, await db.AssociationRegistrations.CountAsync());
        Assert.Equal(0, await db.AssociationRegistrationHistory.CountAsync());
    }

    [Fact]
    public async Task Submit_WithVerifiedAccount_ReturnsSubmitted()
    {
        await using var factory = CreateFactory();
        factory.Clock.SetUtcNow(Now);
        using var applicant = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var plan = await CreateCurrentPlanVersionAsync(admin, "ELIGIBLE_SUBMIT", Now);
        var draft = await CreateDraftAsync(applicant, plan.PlanVersionId);

        var submitted = await PostAndReadAsync<AssociationRegistrationResponse>(applicant,
            $"/api/association-registrations/{draft.AssociationRegistrationId}/submit", null);

        Assert.Equal(AssociationRegistrationStatus.SUBMITTED, submitted.Status);
        Assert.Equal(draft.History.Count + 1, submitted.History.Count);
    }

    [Theory]
    [InlineData("unavailable", HttpStatusCode.ServiceUnavailable)]
    [InlineData("dependency-error", HttpStatusCode.ServiceUnavailable)]
    [InlineData("missing", HttpStatusCode.Forbidden)]
    [InlineData("unverified", HttpStatusCode.Forbidden)]
    [InlineData("inactive", HttpStatusCode.Forbidden)]
    [InlineData("unusable", HttpStatusCode.Forbidden)]
    [InlineData("mismatch", HttpStatusCode.Forbidden)]
    [InlineData("unexpected-error", HttpStatusCode.InternalServerError)]
    public async Task Submit_WhenEligibilityChanges_ReturnsProblemAndPreservesDraft(
        string scenario, HttpStatusCode expectedStatus)
    {
        await using var factory = CreateFactory();
        factory.Clock.SetUtcNow(Now);
        using var applicant = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var plan = await CreateCurrentPlanVersionAsync(admin, "ELIGIBILITY_CHANGE", Now);
        var draft = await CreateDraftAsync(applicant, plan.PlanVersionId);
        ConfigureAccountEligibility(factory, scenario);
        factory.Clock.SetUtcNow(Now.AddMinutes(1));

        using var response = await applicant.PostAsync(
            $"/api/association-registrations/{draft.AssociationRegistrationId}/submit", null);

        await AssertEligibilityProblemAsync(response, expectedStatus);
        // Read in a separate request/DbContext to verify persisted state, not tracked state.
        using var read = await applicant.GetAsync($"/api/association-registrations/{draft.AssociationRegistrationId}");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var after = await ReadAsync<AssociationRegistrationResponse>(read);
        Assert.Equal(AssociationRegistrationStatus.DRAFT, after.Status);
        Assert.Equal(draft.History.ToArray(), after.History.ToArray());
        Assert.Equal(draft.UpdatedAt, after.UpdatedAt);
        Assert.Equal(draft.Version, after.Version);
        Assert.Null(after.SubmittedAt);
    }

    [Fact]
    public async Task CreateDraft_WithSpoofedAccountInBody_UsesAuthenticatedIdentity()
    {
        await using var factory = CreateFactory();
        var authenticatedId = Guid.NewGuid();
        var spoofedId = Guid.NewGuid();
        using var applicant = factory.CreateAuthenticatedClient(accountId: authenticatedId);
        var body = new
        {
            legalName = "Eligibility Association",
            shortName = "ELIGIBILITY",
            contactEmail = "contact@example.com",
            representativeName = "Applicant",
            representativeEmail = "applicant@example.com",
            submittedByAccountId = spoofedId,
            accountId = spoofedId
        };
        Guid? verifiedId = null;
        factory.IamAccount.Resolve = accountId =>
        {
            verifiedId = accountId;
            return new IamAccountStatusResult(accountId, true, true, true, true, true);
        };

        using var response = await PostAsync(applicant, "/api/association-registrations", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var draft = await ReadAsync<AssociationRegistrationResponse>(response);
        Assert.Equal(authenticatedId, draft.SubmittedByAccountId);
        Assert.Equal(authenticatedId, verifiedId);
    }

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
    public async Task Registration_EndToEndInformationRoundsAndRejection_PreservesEvidence()
    {
        await using var factory = CreateFactory();
        factory.Clock.SetUtcNow(Now);
        var applicantId = Guid.NewGuid();
        var otherApplicantId = Guid.NewGuid();
        using var applicant = factory.CreateAuthenticatedClient(accountId: applicantId);
        using var otherApplicant = factory.CreateAuthenticatedClient(accountId: otherApplicantId);
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var planVersion = await CreateCurrentPlanVersionAsync(admin, "REGISTRATION_FLOW", Now);

        var draft = await CreateDraftAsync(applicant, requestedPlanVersionId: null);
        factory.Clock.SetUtcNow(Now.AddMinutes(1));
        using var updateResponse = await PutAsync(
            applicant,
            $"/api/association-registrations/{draft.AssociationRegistrationId}",
            NewUpdateRequest(planVersion.PlanVersionId, "Updated Association"));
        var updated = await ReadAsync<AssociationRegistrationResponse>(updateResponse);
        Assert.Equal("Updated Association", updated.LegalName);
        var mine = await applicant.GetFromJsonAsync<AssociationRegistrationListItemResponse[]>(
            "/api/association-registrations/mine",
            JsonOptions);
        Assert.Equal(
            draft.AssociationRegistrationId,
            Assert.Single(mine!).AssociationRegistrationId);

        factory.Clock.SetUtcNow(Now.AddMinutes(2));
        var retainedDocument = await AddDocumentAsync(
            applicant,
            draft.AssociationRegistrationId,
            "BUSINESS_LICENSE",
            "license.pdf");
        var removableDocument = await AddDocumentAsync(
            applicant,
            draft.AssociationRegistrationId,
            "OTHER",
            "temporary.pdf");
        using var deleteResponse = await applicant.DeleteAsync(
            $"/api/association-registrations/{draft.AssociationRegistrationId}/documents/{removableDocument.AssociationRegistrationDocumentId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        using var otherRead = await otherApplicant.GetAsync(
            $"/api/association-registrations/{draft.AssociationRegistrationId}");
        using var otherUpdate = await PutAsync(
            otherApplicant,
            $"/api/association-registrations/{draft.AssociationRegistrationId}",
            NewUpdateRequest(planVersion.PlanVersionId, "Stolen"));
        using var otherDelete = await otherApplicant.DeleteAsync(
            $"/api/association-registrations/{draft.AssociationRegistrationId}/documents/{retainedDocument.AssociationRegistrationDocumentId}");
        Assert.Equal(HttpStatusCode.NotFound, otherRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherDelete.StatusCode);

        factory.Clock.SetUtcNow(Now.AddMinutes(3));
        var submitted = await PostAndReadAsync<AssociationRegistrationResponse>(
            applicant,
            $"/api/association-registrations/{draft.AssociationRegistrationId}/submit",
            body: null);
        Assert.Equal(AssociationRegistrationStatus.SUBMITTED, submitted.Status);
        var firstSubmittedAt = submitted.SubmittedAt;

        var adminPage = await admin.GetFromJsonAsync<
            PagedResponse<AssociationRegistrationListItemResponse>>(
            "/api/admin/association-registrations?status=SUBMITTED&page=1&pageSize=10",
            JsonOptions);
        Assert.Equal(draft.AssociationRegistrationId, Assert.Single(adminPage!.Items).AssociationRegistrationId);
        using var normalUserAdminRequest = await applicant.GetAsync(
            "/api/admin/association-registrations");
        Assert.Equal(HttpStatusCode.Forbidden, normalUserAdminRequest.StatusCode);

        factory.Clock.SetUtcNow(Now.AddMinutes(4));
        var underReview = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/start-review",
            body: null);
        Assert.Equal(AssociationRegistrationStatus.UNDER_REVIEW, underReview.Status);

        factory.Clock.SetUtcNow(Now.AddMinutes(5));
        var firstRequestState = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/request-information",
            new RequestRegistrationInformationRequest("Provide the latest charter."));
        var firstRequest = Assert.Single(firstRequestState.InformationRequests);
        Assert.Equal(AssociationRegistrationStatus.NEED_MORE_INFO, firstRequestState.Status);
        using var duplicateOpenRequest = await PostAsync(
            admin,
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/request-information",
            new RequestRegistrationInformationRequest(
                "This must not create another OPEN request."));
        Assert.Equal(HttpStatusCode.Conflict, duplicateOpenRequest.StatusCode);

        factory.Clock.SetUtcNow(Now.AddMinutes(6));
        using var supplementUpdate = await PutAsync(
            applicant,
            $"/api/association-registrations/{draft.AssociationRegistrationId}",
            NewUpdateRequest(planVersion.PlanVersionId, "Updated Association With Charter"));
        Assert.Equal(HttpStatusCode.OK, supplementUpdate.StatusCode);
        var supplementalDocument = await AddDocumentAsync(
            applicant,
            draft.AssociationRegistrationId,
            "CHARTER",
            "charter.pdf");
        using var historicalDelete = await applicant.DeleteAsync(
            $"/api/association-registrations/{draft.AssociationRegistrationId}/documents/{retainedDocument.AssociationRegistrationDocumentId}");
        Assert.Equal(HttpStatusCode.Conflict, historicalDelete.StatusCode);
        var respondedOnce = await PostAndReadAsync<AssociationRegistrationResponse>(
            applicant,
            $"/api/association-registrations/{draft.AssociationRegistrationId}/information-requests/{firstRequest.InformationRequestId}/respond",
            new RespondRegistrationInformationRequest("The charter has been added."));
        Assert.Equal(AssociationRegistrationStatus.SUBMITTED, respondedOnce.Status);
        Assert.Equal(firstSubmittedAt, respondedOnce.SubmittedAt);

        factory.Clock.SetUtcNow(Now.AddMinutes(7));
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/start-review",
            body: null);
        factory.Clock.SetUtcNow(Now.AddMinutes(8));
        var secondRequestState = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/request-information",
            new RequestRegistrationInformationRequest("Clarify the representative authority."));
        Assert.Equal(2, secondRequestState.InformationRequests.Count);
        var secondRequest = secondRequestState.InformationRequests.Last();

        factory.Clock.SetUtcNow(Now.AddMinutes(9));
        var respondedTwice = await PostAndReadAsync<AssociationRegistrationResponse>(
            applicant,
            $"/api/association-registrations/{draft.AssociationRegistrationId}/information-requests/{secondRequest.InformationRequestId}/respond",
            new RespondRegistrationInformationRequest("Authority clarified."));
        Assert.All(
            respondedTwice.InformationRequests,
            request => Assert.Equal(InformationRequestStatus.RESPONDED, request.Status));

        factory.Clock.SetUtcNow(Now.AddMinutes(10));
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/start-review",
            body: null);
        factory.Clock.SetUtcNow(Now.AddMinutes(11));
        var rejected = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/reject",
            new RejectAssociationRegistrationRequest("The submitted evidence is insufficient."));

        Assert.Equal(AssociationRegistrationStatus.REJECTED, rejected.Status);
        Assert.Null(rejected.ApprovedTenantId);
        Assert.Contains(
            rejected.Documents,
            document => document.AssociationRegistrationDocumentId
                == retainedDocument.AssociationRegistrationDocumentId);
        Assert.Contains(
            rejected.Documents,
            document => document.AssociationRegistrationDocumentId
                == supplementalDocument.AssociationRegistrationDocumentId);
        Assert.Equal(2, rejected.Documents.Count);
        Assert.Equal(2, rejected.InformationRequests.Count);
        Assert.Equal(
            new[]
            {
                AssociationRegistrationStatus.DRAFT,
                AssociationRegistrationStatus.SUBMITTED,
                AssociationRegistrationStatus.UNDER_REVIEW,
                AssociationRegistrationStatus.NEED_MORE_INFO,
                AssociationRegistrationStatus.SUBMITTED,
                AssociationRegistrationStatus.UNDER_REVIEW,
                AssociationRegistrationStatus.NEED_MORE_INFO,
                AssociationRegistrationStatus.SUBMITTED,
                AssociationRegistrationStatus.UNDER_REVIEW,
                AssociationRegistrationStatus.REJECTED
            },
            rejected.History.Select(history => history.ToStatus));

        using var applicantDetailResponse = await applicant.GetAsync(
            $"/api/association-registrations/{draft.AssociationRegistrationId}");
        Assert.Equal(HttpStatusCode.OK, applicantDetailResponse.StatusCode);
        using var approveResponse = await admin.PostAsync(
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/approve",
            content: null);
        Assert.Equal(HttpStatusCode.Conflict, approveResponse.StatusCode);
        await using var rejectedScope = factory.Services.CreateAsyncScope();
        Assert.Equal(
            0,
            await rejectedScope.ServiceProvider
                .GetRequiredService<PlatformTenantDbContext>()
                .Tenants
                .CountAsync());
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

    [Fact]
    public async Task Approve_WhenSaveFailsBeforeCommit_RollsBackBusinessStateAndBothOutboxRequests()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true, new FailApprovalBeforeCommit());
        factory.Clock.SetUtcNow(Now);
        using var applicant = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var version = await CreateCurrentPlanVersionAsync(admin, "APPROVAL_ROLLBACK", Now);
        var draft = await CreateDraftAsync(applicant, version.PlanVersionId);
        await PostAndReadAsync<AssociationRegistrationResponse>(applicant,
            $"/api/association-registrations/{draft.AssociationRegistrationId}/submit", null);
        var review = await PostAndReadAsync<AssociationRegistrationResponse>(admin,
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/start-review", null);

        using var response = await admin.PostAsync(
            $"/api/admin/association-registrations/{draft.AssociationRegistrationId}/approve", null);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var registration = await db.AssociationRegistrations.Include(item => item.History).SingleAsync();
        Assert.Equal(AssociationRegistrationStatus.UNDER_REVIEW, registration.Status);
        Assert.Null(registration.ApprovedTenantId);
        Assert.Equal(review.History.Count, registration.History.Count);
        Assert.Equal(review.Version, registration.Version);
        Assert.Empty(await db.Tenants.ToArrayAsync());
        Assert.Empty(await db.TenantProfiles.ToArrayAsync());
        Assert.Empty(await db.TenantSubscriptions.ToArrayAsync());
        Assert.Empty(await db.TenantStatusHistory.ToArrayAsync());
        Assert.Empty(await db.OutboxMessages.ToArrayAsync());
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

    [Theory]
    [InlineData("INACTIVE")]
    [InlineData("EXPIRED")]
    [InlineData("FUTURE")]
    public async Task Approve_WhenPlanVersionIsNoLongerSelectable_ReturnsConflict(
        string scenario)
    {
        await using var factory = CreateFactory();
        factory.Clock.SetUtcNow(Now);
        using var applicant = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var effectiveTo = scenario == "EXPIRED" ? Now.AddMinutes(5) : (DateTimeOffset?)null;
        var (plan, version) = await CreatePlanVersionAsync(
            admin,
            $"APPROVE_{scenario}",
            Now.AddDays(-1),
            effectiveTo);
        var registration = await CreateDraftAsync(applicant, version.PlanVersionId);
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            applicant,
            $"/api/association-registrations/{registration.AssociationRegistrationId}/submit",
            body: null);
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/start-review",
            body: null);
        if (scenario == "INACTIVE")
        {
            using var updatePlan = await PutAsync(
                admin,
                $"/api/admin/platform/plans/{plan.PlanId}",
                new UpdatePlatformPlanRequest(plan.Name, plan.Description, CatalogStatus.INACTIVE));
            Assert.Equal(HttpStatusCode.OK, updatePlan.StatusCode);
        }
        else if (scenario == "EXPIRED")
        {
            factory.Clock.SetUtcNow(effectiveTo!.Value);
        }
        else
        {
            factory.Clock.SetUtcNow(version.EffectiveFrom.AddTicks(-1));
        }

        using var approve = await admin.PostAsync(
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/approve",
            content: null);

        Assert.Equal(HttpStatusCode.Conflict, approve.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Equal(
            0,
            await scope.ServiceProvider
                .GetRequiredService<PlatformTenantDbContext>()
                .Tenants
                .CountAsync());
    }

    [Fact]
    public async Task Approve_WithOpenInformationRequest_ReturnsConflictAndCreatesNoTenant()
    {
        await using var factory = CreateFactory();
        factory.Clock.SetUtcNow(Now);
        using var applicant = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var version = await CreateCurrentPlanVersionAsync(admin, "APPROVE_OPEN_REQUEST", Now);
        var registration = await CreateDraftAsync(applicant, version.PlanVersionId);
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            applicant,
            $"/api/association-registrations/{registration.AssociationRegistrationId}/submit",
            body: null);
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/start-review",
            body: null);
        _ = await PostAndReadAsync<AssociationRegistrationResponse>(
            admin,
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/request-information",
            new RequestRegistrationInformationRequest("More information is required."));

        using var approve = await admin.PostAsync(
            $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/approve",
            content: null);

        Assert.Equal(HttpStatusCode.Conflict, approve.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Equal(
            0,
            await scope.ServiceProvider
                .GetRequiredService<PlatformTenantDbContext>()
                .Tenants
                .CountAsync());
    }

    [Theory]
    [InlineData(AssociationRegistrationStatus.DRAFT)]
    [InlineData(AssociationRegistrationStatus.SUBMITTED)]
    [InlineData(AssociationRegistrationStatus.UNDER_REVIEW)]
    [InlineData(AssociationRegistrationStatus.NEED_MORE_INFO)]
    public async Task Withdraw_FromAllowedState_PersistsRegistration(
        AssociationRegistrationStatus state)
    {
        await using var factory = CreateFactory();
        factory.Clock.SetUtcNow(Now);
        using var applicant = factory.CreateAuthenticatedClient(accountId: Guid.NewGuid());
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var version = await CreateCurrentPlanVersionAsync(admin, $"WITHDRAW_{state}", Now);
        var registration = await CreateDraftAsync(applicant, version.PlanVersionId);
        if (state != AssociationRegistrationStatus.DRAFT)
        {
            registration = await PostAndReadAsync<AssociationRegistrationResponse>(
                applicant,
                $"/api/association-registrations/{registration.AssociationRegistrationId}/submit",
                body: null);
        }

        if (state is AssociationRegistrationStatus.UNDER_REVIEW
            or AssociationRegistrationStatus.NEED_MORE_INFO)
        {
            registration = await PostAndReadAsync<AssociationRegistrationResponse>(
                admin,
                $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/start-review",
                body: null);
        }

        if (state == AssociationRegistrationStatus.NEED_MORE_INFO)
        {
            registration = await PostAndReadAsync<AssociationRegistrationResponse>(
                admin,
                $"/api/admin/association-registrations/{registration.AssociationRegistrationId}/request-information",
                new RequestRegistrationInformationRequest("More evidence is required."));
        }

        var withdrawn = await PostAndReadAsync<AssociationRegistrationResponse>(
            applicant,
            $"/api/association-registrations/{registration.AssociationRegistrationId}/withdraw",
            new WithdrawAssociationRegistrationRequest("Applicant cancelled."));
        using var getResponse = await applicant.GetAsync(
            $"/api/association-registrations/{registration.AssociationRegistrationId}");

        Assert.Equal(AssociationRegistrationStatus.WITHDRAWN, withdrawn.Status);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        Assert.Null(withdrawn.ApprovedTenantId);
        await using var withdrawnScope = factory.Services.CreateAsyncScope();
        Assert.Equal(
            0,
            await withdrawnScope.ServiceProvider
                .GetRequiredService<PlatformTenantDbContext>()
                .Tenants
                .CountAsync());
    }

    [Fact]
    public async Task CreateDraft_WithUnknownPlanVersion_ReturnsNotFound()
    {
        await using var factory = CreateFactory();
        using var applicant = factory.CreateAuthenticatedClient();

        using var response = await PostAsync(
            applicant,
            "/api/association-registrations",
            NewCreateRequest(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("INACTIVE")]
    [InlineData("EXPIRED")]
    [InlineData("FUTURE")]
    public async Task Submit_WithNonSelectablePlanVersion_ReturnsConflict(string scenario)
    {
        await using var factory = CreateFactory();
        factory.Clock.SetUtcNow(Now);
        using var applicant = factory.CreateAuthenticatedClient();
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        var from = scenario switch
        {
            "EXPIRED" => Now.AddMonths(-2),
            "FUTURE" => Now.AddDays(1),
            _ => Now.AddDays(-1)
        };
        var to = scenario == "EXPIRED" ? Now.AddDays(-1) : (DateTimeOffset?)null;
        var (plan, version) = await CreatePlanVersionAsync(
            admin,
            $"NON_SELECTABLE_{scenario}",
            from,
            to);
        if (scenario == "INACTIVE")
        {
            using var update = await PutAsync(
                admin,
                $"/api/admin/platform/plans/{plan.PlanId}",
                new UpdatePlatformPlanRequest(plan.Name, plan.Description, CatalogStatus.INACTIVE));
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        }

        var registration = await CreateDraftAsync(applicant, version.PlanVersionId);
        using var response = await applicant.PostAsync(
            $"/api/association-registrations/{registration.AssociationRegistrationId}/submit",
            content: null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ConcurrentTrackedUpdates_UseVersionConcurrencyToken()
    {
        await using var factory = CreateFactory();
        var applicantId = Guid.NewGuid();
        using var applicant = factory.CreateAuthenticatedClient(accountId: applicantId);
        var registration = await CreateDraftAsync(applicant, requestedPlanVersionId: null);
        await using var firstScope = factory.Services.CreateAsyncScope();
        await using var secondScope = factory.Services.CreateAsyncScope();
        var firstRepository = firstScope.ServiceProvider
            .GetRequiredService<IAssociationRegistrationRepository>();
        var secondRepository = secondScope.ServiceProvider
            .GetRequiredService<IAssociationRegistrationRepository>();
        var first = await firstRepository.GetOwnedForUpdateAsync(
            registration.AssociationRegistrationId,
            applicantId,
            CancellationToken.None);
        var second = await secondRepository.GetOwnedForUpdateAsync(
            registration.AssociationRegistrationId,
            applicantId,
            CancellationToken.None);
        first!.UpdateDetails(
            "First update",
            null,
            "first@example.com",
            null,
            null,
            "First Representative",
            "first.rep@example.com",
            null,
            Now.AddMinutes(1));
        second!.UpdateDetails(
            "Second update",
            null,
            "second@example.com",
            null,
            null,
            "Second Representative",
            "second.rep@example.com",
            null,
            Now.AddMinutes(1));

        await firstRepository.SaveChangesAsync(CancellationToken.None);
        var conflict = await Assert.ThrowsAsync<ConflictException>(() =>
            secondRepository.SaveChangesAsync(CancellationToken.None));
        Assert.IsType<DbUpdateConcurrencyException>(conflict.InnerException);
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
