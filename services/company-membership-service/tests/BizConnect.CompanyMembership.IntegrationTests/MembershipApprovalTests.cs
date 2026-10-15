using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class MembershipApprovalTests(PostgreSqlFixture fixture)
{
    private static async Task<(MembershipScenario Scenario, MembershipPackage Package, MembershipApplicationView App)> Prepare(TestDatabase db, BusinessApi api)
    {
        var s = new MembershipScenario(); await s.SeedAsync(db, api); var package = await s.PackageAsync(api);
        var app = await s.CreateAsync(api);
        app = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(app.Application.ApplicationId) + "/submit", new { version = 0 }, s.Owner);
        return (s, package, app);
    }
    private static object Input(MembershipPackage package, MembershipApplication app, DateTimeOffset? due = null) =>
        new { version = app.Version, decisionReason = "Eligibility reviewed" };
    private static Task<MembershipApprovalResult> Approve(BusinessApi api, MembershipScenario s, MembershipPackage package, MembershipApplication app, DateTimeOffset? due = null) =>
        api.PostAsync<MembershipApprovalResult>(s.Review(app.ApplicationId) + "/approve", Input(package, app, due ?? DateTimeOffset.UtcNow.AddDays(2)), s.Admin);
    private static string PurchasePath(MembershipScenario s, MembershipApprovalResult result) => $"/api/companies/{s.Company.CompanyId}/memberships/{result.Membership.MembershipId}/package-subscriptions";
    private static Task<PackagePurchaseResult> Purchase(BusinessApi api, MembershipScenario s, MembershipPackage package, MembershipApprovalResult result) =>
        api.PostAsync<PackagePurchaseResult>(PurchasePath(s, result), new { packageVersionId = package.CurrentVersionId, clientRequestId = Guid.NewGuid() }, s.Owner);
    private static Task<PackagePurchaseResult> RetryPurchase(BusinessApi api, MembershipScenario s, MembershipApprovalResult result, Guid id) =>
        api.PostAsync<PackagePurchaseResult>(PurchasePath(s, result) + "/" + id + "/billing-invoice/retry", new { }, s.Owner);
    private static async Task<MembershipApprovalResult> ApproveAndPurchase(BusinessApi api, MembershipScenario s, MembershipPackage package, MembershipApplication app)
    {
        var approved = await Approve(api, s, package, app);
        var purchase = await Purchase(api, s, package, approved);
        // This detached response is only the event fixture; persisted membership SourceId stays the application.
        approved.Membership.SourceId = purchase.Purchase.Subscription.SubscriptionId;
        approved.Membership.BillingInvoiceId = purchase.Purchase.Subscription.BillingInvoiceId;
        return approved;
    }
    private static BillingInvoiceEvent Event(Membership member, string status = "PAID")
    {
        var now = DateTimeOffset.UtcNow;
        var payload = new InvoiceStatusChangedV1(member.BillingInvoiceId!.Value, "MEMBERSHIP_FEE", member.SourceId!.Value, member.TenantId,
            "COMPANY", member.CompanyId, "TENANT", member.TenantId, "ISSUED", status, now);
        return new(Guid.NewGuid(), MembershipBillingRules.StatusChanged, 1, JsonSerializer.Serialize(payload, BusinessApi.Json), now);
    }
    private static async Task<BillingEventResult> Handle(TestDatabase db, IBillingMembershipFeeClient billing, BillingInvoiceEvent message)
    {
        await using var context = db.OpenContext();
        return await new BillingInvoiceStatusHandler(new CompanyStore(context), TimeProvider.System, billing).HandleVerifiedBillingAsync(message, default);
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ApprovalWithoutFeePolicy_CreatesUnpurchasedMembershipAndRejectsDuplicates()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { TimeoutAll = true }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        var result = await Approve(api, s, package, app.Application);
        Assert.Equal("AWAITING_PACKAGE_SELECTION", result.InvoiceProvisioningStatus);
        Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status); Assert.Null(result.Membership.PackageId); Assert.Null(result.Membership.BillingInvoiceId);
        Assert.Empty(handler.Requests); Assert.Empty(handler.Calls);
        await api.SendAsync(HttpMethod.Post, s.Review(app.Application.ApplicationId) + "/approve", Input(package, app.Application), s.Admin, HttpStatusCode.Conflict);
        var second = await s.CreateAsync(api);
        second = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(second.Application.ApplicationId) + "/submit", new { version = 0 }, s.Owner);
        Assert.Contains("MEMBERSHIP_ALREADY_EXISTS", await api.SendAsync(HttpMethod.Post, s.Review(second.Application.ApplicationId) + "/approve", Input(package, second.Application), s.Admin, HttpStatusCode.Conflict));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task OwnerPurchase_UsesSeparateObligationAndImmutablePrice_WithoutActivation()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        var result = await Approve(api, s, package, app.Application);
        Assert.Null(result.Membership.BillingInvoiceId); Assert.Empty(handler.Requests);
        var bought = await Purchase(api, s, package, result);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(bought.Purchase.Subscription.SubscriptionId, request.MembershipFeeObligationId);
        Assert.NotEqual(app.Application.ApplicationId, request.MembershipFeeObligationId);
        Assert.Equal(package.CurrentVersionId, request.PackageVersionId); Assert.Equal(package.Price, request.Amount); Assert.Equal(package.BillingCycle, request.BillingCycle);
        Assert.Equal("PROVISIONED", bought.InvoiceProvisioningStatus);
        await using var verify = db.OpenContext(); var member = await verify.Memberships.SingleAsync();
        Assert.Equal(MembershipStatus.PENDING_FEE, member.Status); Assert.Null(member.ActivatedAt); Assert.Null(member.StartsAt);
        Assert.Empty(await verify.OutboxMessages.Where(x => x.EventType == "company.membership.fee_invoice_requested.v1").ToArrayAsync());
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ApprovalAndPurchase_IgnoreLegacyFeePolicyWithoutGrantingFreeAccess()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { TimeoutAll = true }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        var approved = await Approve(api, s, package, app.Application);
        Assert.Empty(handler.Calls);
        handler.TimeoutAll = false;
        var bought = await Purchase(api, s, package, approved);
        Assert.Equal("PROVISIONED", bought.InvoiceProvisioningStatus);
        Assert.DoesNotContain(handler.Calls, x => x.Path.StartsWith("/api/internal/billing/membership-fee-policy", StringComparison.Ordinal));
        await using var verify = db.OpenContext(); Assert.Equal(MembershipStatus.PENDING_FEE, (await verify.Memberships.SingleAsync()).Status);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task PurchaseTimeout_IsDurablePending_AndRetryReusesOriginalDue()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { TimeoutCreate = true }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        var approved = await Approve(api, s, package, app.Application); var bought = await Purchase(api, s, package, approved);
        Assert.Equal("BILLING_TIMEOUT", bought.InvoiceProvisioningStatus); Assert.Null(bought.Purchase.Subscription.BillingInvoiceId);
        handler.TimeoutCreate = false; handler.CreateStatus = HttpStatusCode.OK;
        var recovery = await RetryPurchase(api, s, approved, bought.Purchase.Subscription.SubscriptionId);
        Assert.Equal(handler.InvoiceId, recovery.Purchase.Subscription.BillingInvoiceId);
        Assert.Equal(2, handler.Requests.Count); Assert.All(handler.Requests, x => Assert.Equal(bought.Purchase.Subscription.DueAt, x.DueAt));
        Assert.All(handler.Requests, x => Assert.Equal(bought.Purchase.Subscription.SubscriptionId, x.MembershipFeeObligationId));
        await using var verify = db.OpenContext(); Assert.Single(await verify.MembershipPackageSubscriptions.ToArrayAsync()); Assert.Null((await verify.Memberships.SingleAsync()).ActivatedAt);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task LostCreateResponse_ReconcilesLookupWithoutSecondSend_ConflictsAnd422NeverConvertToFree()
    {
        foreach (var failure in new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity })
        {
            await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { CreateStatus = failure }; using var billing = handler.Client();
            await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
            var approved = await Approve(api, s, package, app.Application); var bought = await Purchase(api, s, package, approved);
            Assert.NotEqual("PROVISIONED", bought.InvoiceProvisioningStatus);
            handler.LookupStatus = HttpStatusCode.OK; var count = handler.Requests.Count;
            var recovery = await RetryPurchase(api, s, approved, bought.Purchase.Subscription.SubscriptionId);
            Assert.Equal("PROVISIONED", recovery.InvoiceProvisioningStatus); Assert.Equal(count, handler.Requests.Count);
            await using var verify = db.OpenContext(); Assert.Equal(MembershipStatus.PENDING_FEE, (await verify.Memberships.SingleAsync()).Status);
        }
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ApprovalAndRetry_AuthorizationIsolationMassAssignmentAndStaleVersionsAreEnforced()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { TimeoutCreate = true }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        var path = s.Review(app.Application.ApplicationId) + "/approve";
        foreach (var token in new[] { s.OtherAdmin, s.Owner, s.SuperAdmin, s.Custom }) await api.SendAsync(HttpMethod.Post, path, Input(package, app.Application), token, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, path, new { version = 0 }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, path, new { version = app.Application.Version, amount = 1 }, s.Admin, HttpStatusCode.BadRequest);
        var approved = await Approve(api, s, package, app.Application); var purchasePath = PurchasePath(s, approved);
        foreach (var token in new[] { s.OtherOwner, s.Admin, s.SuperAdmin }) await api.SendAsync(HttpMethod.Post, purchasePath, new { packageVersionId = package.CurrentVersionId, clientRequestId = Guid.NewGuid() }, token, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, purchasePath, new { packageVersionId = package.CurrentVersionId, clientRequestId = Guid.NewGuid(), amount = 1 }, s.Owner, HttpStatusCode.BadRequest);
        var bought = await Purchase(api, s, package, approved);
        foreach (var token in new[] { s.OtherOwner, s.Admin, s.SuperAdmin }) await api.SendAsync(HttpMethod.Post, purchasePath + "/" + bought.Purchase.Subscription.SubscriptionId + "/billing-invoice/retry", new { }, token, HttpStatusCode.Forbidden);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task AcceptanceRevalidatesSaApprovalAndActiveCompany()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        var path = s.Review(app.Application.ApplicationId) + "/approve";
        await using (var edit = db.OpenContext()) { (await edit.BusinessRegistrations.SingleAsync(x => x.CompanyId == s.Company.CompanyId)).Status = BusinessRegistrationStatus.REJECTED; await edit.SaveChangesAsync(); }
        Assert.Contains("BUSINESS_REGISTRATION_NOT_APPROVED", await api.SendAsync(HttpMethod.Post, path, Input(package, app.Application), s.Admin, HttpStatusCode.Conflict));
        await using (var edit = db.OpenContext()) { (await edit.BusinessRegistrations.SingleAsync(x => x.CompanyId == s.Company.CompanyId)).Status = BusinessRegistrationStatus.APPROVED; (await edit.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId)).Status = CompanyStatus.SUSPENDED; await edit.SaveChangesAsync(); }
        Assert.Contains("COMPANY_NOT_ACTIVE", await api.SendAsync(HttpMethod.Post, path, Input(package, app.Application), s.Admin, HttpStatusCode.Conflict));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task InvitationApplication_PreservesTraceabilityAndUsesSeparatePurchaseObligation()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var s = new MembershipScenario(); await s.SeedAsync(db, api); var package = await s.PackageAsync(api);
        var invitation = await api.PostAsync<MembershipInvitationView>(s.Catalog + "/membership-invitations", new { companyId = s.Company.CompanyId, proposedPackageId = package.PackageId }, s.Admin, HttpStatusCode.Created);
        var accepted = await api.PostAsync<InvitationAcceptanceView>("/api/companies/" + s.Company.CompanyId + "/membership-invitations/" + invitation.Invitation.InvitationId + "/accept", new { }, s.Owner);
        await using (var verify = db.OpenContext()) Assert.Empty(await verify.Memberships.ToArrayAsync());
        var app = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(accepted.Application.Application.ApplicationId) + "/submit", new { version = 0 }, s.Owner);
        var result = await Approve(api, s, package, app.Application, DateTimeOffset.UtcNow.AddDays(2));
        Assert.Equal(invitation.Invitation.InvitationId, result.Application.InvitationId); Assert.Equal(MembershipSourceType.APPLICATION, result.Membership.SourceType);
        Assert.Equal(result.Application.ApplicationId, result.Membership.SourceId); Assert.Empty(handler.Requests);
        var bought = await Purchase(api, s, package, result);
        Assert.Equal(bought.Purchase.Subscription.SubscriptionId, Assert.Single(handler.Requests).MembershipFeeObligationId);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ConcurrentApprovals_CommitOneMembershipAndOneDecisionOnly()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { TimeoutAll = true }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        async Task<HttpStatusCode> Send()
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, s.Review(app.Application.ApplicationId) + "/approve") { Content = JsonContent.Create(Input(package, app.Application, DateTimeOffset.UtcNow.AddDays(2))) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", s.Admin); using var response = await api.Client.SendAsync(request); return response.StatusCode;
        }
        var results = await Task.WhenAll(Send(), Send()); Assert.Single(results, x => x == HttpStatusCode.OK); Assert.Single(results, x => x == HttpStatusCode.Conflict);
        await using var verify = db.OpenContext(); Assert.Single(await verify.Memberships.ToArrayAsync()); Assert.Single(await verify.MembershipHistories.ToArrayAsync());
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task PaidEvent_IsAtomicInboxActivation_IdempotentUnderConcurrentSameAndDistinctEventIds()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        var result = await ApproveAndPurchase(api, s, package, app.Application); var message = Event(result.Membership); handler.InvoiceStatus = "PAID"; handler.LookupStatus = HttpStatusCode.OK;
        var results = await Task.WhenAll(Handle(db, billing, message), Handle(db, billing, message), Handle(db, billing, message with { EventId = Guid.NewGuid() }));
        Assert.All(results, x => Assert.True(x.Processed)); Assert.Single(results, x => x.Duplicate);
        await using var verify = db.OpenContext(); var member = await verify.Memberships.SingleAsync();
        Assert.Equal(MembershipStatus.ACTIVE, member.Status); Assert.NotNull(member.StartsAt); Assert.NotNull(member.ActivatedAt);
        Assert.Equal(1, await verify.MembershipHistories.CountAsync(x => x.EventType == "PACKAGE_PAID")); Assert.Equal(2, await verify.InboxMessages.CountAsync());
        Assert.All(await verify.InboxMessages.ToArrayAsync(), x => Assert.Equal(InboxStatus.PROCESSED, x.Status));
        var timestamp = member.ActivatedAt; var version = member.Version;
        Assert.True((await Handle(db, billing, message)).Duplicate);
        await verify.Entry(member).ReloadAsync(); Assert.Equal(timestamp, member.ActivatedAt); Assert.Equal(version, member.Version);
        var altered = JsonSerializer.Deserialize<InvoiceStatusChangedV1>(message.Payload, BusinessApi.Json)! with { InvoiceId = Guid.NewGuid() };
        Assert.Equal("EVENT_ID_CONFLICT", (await Handle(db, billing, message with { Payload = JsonSerializer.Serialize(altered, BusinessApi.Json) })).ErrorCode);
        Assert.Equal(1, await verify.OutboxMessages.CountAsync(x => x.EventType == "company.membership.activated.v1"));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task WrongCorrelationsUnsupportedContractsAndNonPaidEvents_NeverActivateOrCancel()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        var approved = await ApproveAndPurchase(api, s, package, app.Application); var message = Event(approved.Membership); handler.InvoiceStatus = "PAID"; handler.LookupStatus = HttpStatusCode.OK;
        var original = JsonSerializer.Deserialize<InvoiceStatusChangedV1>(message.Payload, BusinessApi.Json)!;
        foreach (var invalid in new[] { original with { InvoiceId = Guid.NewGuid() }, original with { TenantId = Guid.NewGuid() },
            original with { PayerId = Guid.NewGuid() }, original with { PayerType = "ACCOUNT" }, original with { PayeeId = Guid.NewGuid() },
            original with { PayeeType = "PLATFORM" }, original with { SourceType = "EVENT_FEE" }, original with { SourceId = Guid.NewGuid() },
            original with { ToStatus = "UNKNOWN" } })
            Assert.False((await Handle(db, billing, message with { EventId = Guid.NewGuid(), Payload = JsonSerializer.Serialize(invalid, BusinessApi.Json) })).Processed);
        foreach (var bad in new[] { message with { EventId = Guid.NewGuid(), EventType = "unknown" }, message with { EventId = Guid.NewGuid(), PayloadVersion = 2 },
            message with { EventId = Guid.NewGuid(), Payload = "{malformed}" }, message with { EventId = Guid.NewGuid(), Payload = "{}" },
            message with { EventId = Guid.NewGuid(), Payload = null! }, message with { EventId = Guid.NewGuid(), Payload = " " },
            message with { EventId = Guid.NewGuid(), Payload = message.Payload.TrimEnd('}') + ",\"unknown\":\"rejected\"}" } }) Assert.False((await Handle(db, billing, bad)).Processed);
        foreach (var status in new[] { "PARTIALLY_PAID", "ISSUED", "OVERDUE", "VOID" }) Assert.True((await Handle(db, billing, Event(approved.Membership, status))).Processed);
        await using (var verify = db.OpenContext()) { Assert.Equal(MembershipStatus.PENDING_FEE, (await verify.Memberships.SingleAsync()).Status); Assert.Equal(0, await verify.MembershipHistories.CountAsync(x => x.EventType == "PACKAGE_PAID")); Assert.Equal(16, await verify.InboxMessages.CountAsync(x => x.Status == InboxStatus.FAILED)); }
        handler.InvoiceStatus = "VOID";
        Assert.Equal("BILLING_CURRENT_PAID_EVIDENCE_REQUIRED", (await Handle(db, billing, message)).ErrorCode);
        handler.InvoiceStatus = "PAID";
        var stale = original with { OccurredAt = approved.Membership.CreatedAt.AddMinutes(-1) };
        Assert.Equal("BILLING_EVENT_STALE_OR_FUTURE", (await Handle(db, billing, message with { EventId = Guid.NewGuid(), OccurredAt = stale.OccurredAt, Payload = JsonSerializer.Serialize(stale, BusinessApi.Json) })).ErrorCode);
        Assert.True((await Handle(db, billing, message)).Processed);
        Assert.True((await Handle(db, billing, Event(approved.Membership))).Processed);
        await using (var verify = db.OpenContext()) Assert.Equal(MembershipStatus.ACTIVE, (await verify.Memberships.SingleAsync()).Status);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task FailedPaidCorrelation_CanRecoverAfterInvoiceReferenceExists_AndStaleWritesCannotOverwriteActivation()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { TimeoutCreate = true }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, package, app) = await Prepare(db, api);
        var approved = await ApproveAndPurchase(api, s, package, app.Application);
        var message = Event(WithInvoice(approved.Membership, handler.InvoiceId));
        Assert.False((await Handle(db, billing, message)).Processed);
        handler.TimeoutCreate = false; handler.LookupStatus = HttpStatusCode.OK;
        var recovery = await RetryPurchase(api, s, approved, approved.Membership.SourceId!.Value);
        handler.InvoiceStatus = "PAID";
        await using var stale = db.OpenContext(); var staleMember = await stale.Memberships.SingleAsync();
        Assert.True((await Handle(db, billing, message)).Processed);
        staleMember.Status = MembershipStatus.PENDING_FEE; staleMember.UpdatedAt = DateTimeOffset.UtcNow;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync());
        await using var verify = db.OpenContext(); Assert.Equal(InboxStatus.PROCESSED, (await verify.InboxMessages.SingleAsync()).Status);
        Assert.Equal(1, (await verify.InboxMessages.SingleAsync()).RetryCount); Assert.Equal(MembershipStatus.ACTIVE, (await verify.Memberships.SingleAsync()).Status);
    }
    private static Membership WithInvoice(Membership member, Guid invoice)
    { member.BillingInvoiceId = invoice; return member; }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task AfterSqlFailure_RollsBackApprovalAndPaidInboxHistoryOutboxAtomically()
    {
        await using var database = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(database, billing: billing); var (s, package, app) = await Prepare(database, api);
        await using var basis = database.OpenContext();
        var options = new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(basis.Database.GetConnectionString()).AddInterceptors(new FailAfterSave()).Options;
        await using (var failing = new CompanyMembershipDbContext(options))
        {
            var store = new CompanyStore(failing);
            var service = new MembershipApprovalService(store, new ScopedActor(s.ReviewerId, s.Tenant), TimeProvider.System,
                new MembershipQuotaGuard(store, new ControlledMembershipQuota()));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApproveAsync(s.Tenant, app.Application.ApplicationId,
                new MembershipApprovalInput { Version = app.Application.Version }, default));
        }
        await using (var verify = database.OpenContext())
        { Assert.Empty(await verify.Memberships.ToArrayAsync()); Assert.Empty(await verify.MembershipHistories.ToArrayAsync()); Assert.Empty(await verify.OutboxMessages.ToArrayAsync()); Assert.Equal(MembershipApplicationStatus.SUBMITTED, (await verify.MembershipApplications.SingleAsync()).Status); }
        var approved = await ApproveAndPurchase(api, s, package, app.Application); var message = Event(approved.Membership); handler.InvoiceStatus = "PAID"; handler.LookupStatus = HttpStatusCode.OK;
        await using (var failing = new CompanyMembershipDbContext(options))
            await Assert.ThrowsAsync<InvalidOperationException>(() => new BillingInvoiceStatusHandler(new CompanyStore(failing), TimeProvider.System, billing).HandleVerifiedBillingAsync(message, default));
        await using (var verify = database.OpenContext())
        {
            Assert.Equal(MembershipStatus.PENDING_FEE, (await verify.Memberships.SingleAsync()).Status); Assert.Empty(await verify.InboxMessages.ToArrayAsync());
            Assert.Equal(0, await verify.MembershipHistories.CountAsync(x => x.EventType == "PACKAGE_PAID")); Assert.Equal(0, await verify.OutboxMessages.CountAsync(x => x.EventType == "company.membership.activated.v1"));
        }
        Assert.True((await Handle(database, billing, message)).Processed);
    }
    private sealed class ScopedActor(Guid id, Guid tenant) : IBusinessActor
    {
        public Guid AccountId => id;
        public Task AssociationAsync(Guid requested, CancellationToken ct) { Rules.Require(tenant == requested, 403, "SYSTEM_ROLE_SCOPE_REQUIRED"); return Task.CompletedTask; }
        public Task ApplicantAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task OwnerAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task SuperAdminAsync(CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class FailAfterSave : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Controlled failure after SQL writes before commit.");
    }
}
