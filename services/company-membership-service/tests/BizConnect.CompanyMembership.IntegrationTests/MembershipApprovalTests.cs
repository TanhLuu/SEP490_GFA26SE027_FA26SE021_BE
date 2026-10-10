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
    private static async Task<(MembershipScenario Scenario, MembershipTier Tier, MembershipApplicationView App)> Prepare(TestDatabase db, BusinessApi api)
    {
        var s = new MembershipScenario(); await s.SeedAsync(db, api); var tier = await s.TierAsync(api);
        var app = await s.CreateAsync(api, tier.TierId);
        app = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(app.Application.ApplicationId) + "/submit", new { version = 0 }, s.Owner);
        return (s, tier, app);
    }
    private static object Input(MembershipTier tier, MembershipApplication app, DateTimeOffset? due = null) =>
        new { version = app.Version, approvedTierId = tier.TierId, decisionReason = "Eligibility reviewed", membershipFeeDueAt = due };
    private static string Retry(MembershipScenario s, Guid id) => s.Catalog + "/memberships/" + id + "/billing-invoice/retry";
    private static Task<MembershipApprovalResult> Approve(BusinessApi api, MembershipScenario s, MembershipTier tier, MembershipApplication app, DateTimeOffset? due = null) =>
        api.PostAsync<MembershipApprovalResult>(s.Review(app.ApplicationId) + "/approve", Input(tier, app, due ?? DateTimeOffset.UtcNow.AddDays(2)), s.Admin);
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
    public async Task NoFeeConfiguration_AbortsApproval_AndPaidApprovalCannotCreateSecondMembership()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { RuleCount = 0 }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        Assert.Contains("MEMBERSHIP_FEE_CONFIGURATION_REQUIRED", await api.SendAsync(HttpMethod.Post,
            s.Review(app.Application.ApplicationId) + "/approve", Input(tier, app.Application), s.Admin, HttpStatusCode.Conflict));
        await using (var verify = db.OpenContext())
        { Assert.Empty(await verify.Memberships.ToArrayAsync()); Assert.Equal(MembershipApplicationStatus.SUBMITTED, (await verify.MembershipApplications.SingleAsync()).Status); }
        handler.RuleCount = 1;
        var result = await Approve(api, s, tier, app.Application);
        Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status); Assert.Null(result.Membership.ActivatedAt);
        await api.SendAsync(HttpMethod.Post, s.Review(app.Application.ApplicationId) + "/approve", Input(tier, app.Application), s.Admin, HttpStatusCode.Conflict);
        var second = await s.CreateAsync(api, tier.TierId);
        second = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(second.Application.ApplicationId) + "/submit", new { version = 0 }, s.Owner);
        Assert.Contains("MEMBERSHIP_ALREADY_EXISTS", await api.SendAsync(HttpMethod.Post, s.Review(second.Application.ApplicationId) + "/approve", Input(tier, second.Application), s.Admin, HttpStatusCode.Conflict));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task PaidApproval_RequiresExplicitFutureUtcDue_UsesApplicationObligation_AndNeverActivatesOnInvoiceCreation()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        foreach (var due in new DateTimeOffset?[] { null, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1).ToOffset(TimeSpan.FromHours(7)) })
            await api.SendAsync(HttpMethod.Post, s.Review(app.Application.ApplicationId) + "/approve", Input(tier, app.Application, due), s.Admin, HttpStatusCode.BadRequest);
        var validDue = DateTimeOffset.UtcNow.AddDays(2); var result = await Approve(api, s, tier, app.Application, validDue);
        Assert.Equal("PROVISIONED", result.InvoiceProvisioningStatus); Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status);
        Assert.Null(result.Membership.StartsAt); Assert.Null(result.Membership.ActivatedAt); Assert.Equal(handler.InvoiceId, result.Membership.BillingInvoiceId);
        Assert.Equal(MembershipApplicationStatus.APPROVED, result.Application.Status); Assert.Equal(tier.TierId, result.Application.ApprovedTierId);
        Assert.Equal(new MembershipFeeInvoiceRequestV1(app.Application.ApplicationId, s.Tenant, s.Company.CompanyId, tier.TierId, validDue), Assert.Single(handler.Requests));
        await using var verify = db.OpenContext();
        Assert.Equal("APPROVED_PENDING_FEE", (await verify.MembershipHistories.SingleAsync()).EventType);
        var command = await verify.OutboxMessages.SingleAsync(x => x.EventType == MembershipBillingRules.FeeRequested);
        using var json = JsonDocument.Parse(command.Payload); Assert.Equal(5, json.RootElement.EnumerateObject().Count());
        Assert.False(json.RootElement.TryGetProperty("amount", out _)); Assert.False(json.RootElement.TryGetProperty("currency", out _));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task RuleOutageOrMultipleRules_AbortApprovalAndCannotGrantFreeMembership()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        handler.RuleStatus = HttpStatusCode.ServiceUnavailable;
        await api.SendAsync(HttpMethod.Post, s.Review(app.Application.ApplicationId) + "/approve", Input(tier, app.Application), s.Admin, HttpStatusCode.ServiceUnavailable);
        handler.RuleStatus = HttpStatusCode.OK; handler.RuleCount = 2;
        Assert.Contains("BILLING_POLICY_AMBIGUOUS", await api.SendAsync(HttpMethod.Post, s.Review(app.Application.ApplicationId) + "/approve", Input(tier, app.Application), s.Admin, HttpStatusCode.Conflict));
        await using var verify = db.OpenContext(); Assert.Empty(await verify.Memberships.ToArrayAsync()); Assert.Empty(await verify.OutboxMessages.ToArrayAsync());
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, (await verify.MembershipApplications.SingleAsync()).Status);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task InvoiceTimeout_IsDurablePending_RecoveryReadsSameSource_And200RetryReusesOriginalDue()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { TimeoutCreate = true }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        var due = DateTimeOffset.UtcNow.AddDays(3); var result = await Approve(api, s, tier, app.Application, due);
        Assert.Equal("BILLING_TIMEOUT", result.InvoiceProvisioningStatus); Assert.Null(result.Membership.BillingInvoiceId); Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status);
        handler.TimeoutCreate = false; handler.CreateStatus = HttpStatusCode.OK;
        var recovery = await api.PostAsync<MembershipInvoiceResult>(Retry(s, result.Membership.MembershipId), new { version = result.Membership.Version }, s.Admin);
        Assert.Equal(handler.InvoiceId, recovery.Membership.BillingInvoiceId); Assert.Equal(MembershipStatus.PENDING_FEE, recovery.Membership.Status);
        Assert.Equal(2, handler.Requests.Count); Assert.All(handler.Requests, x => Assert.Equal(new MembershipFeeInvoiceRequestV1(app.Application.ApplicationId, s.Tenant, s.Company.CompanyId, tier.TierId, due), x));
        Assert.Contains(handler.Calls, x => x.Path.StartsWith("/api/internal/billing/membership-fee-invoices/by-source/" + app.Application.ApplicationId, StringComparison.Ordinal));
        await api.SendAsync(HttpMethod.Post, Retry(s, recovery.Membership.MembershipId), new { version = recovery.Membership.Version }, s.Admin, HttpStatusCode.Conflict);
        await using var verify = db.OpenContext(); Assert.Single(await verify.Memberships.ToArrayAsync()); Assert.Null((await verify.Memberships.SingleAsync()).ActivatedAt);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task LostCreateResponse_ReconcilesLookupWithoutSecondSend_ConflictsAnd422NeverConvertToFree()
    {
        foreach (var failure in new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity })
        {
            await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { CreateStatus = failure }; using var billing = handler.Client();
            await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
            var result = await Approve(api, s, tier, app.Application, DateTimeOffset.UtcNow.AddDays(1));
            Assert.Equal(failure == HttpStatusCode.Conflict ? "BILLING_OBLIGATION_CONFLICT" : "BILLING_RULE_UNAVAILABLE", result.InvoiceProvisioningStatus);
            Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status); Assert.Null(result.Membership.BillingInvoiceId);
            await api.SendAsync(HttpMethod.Post, Retry(s, result.Membership.MembershipId), new { version = 0 }, s.Admin, failure);
            handler.LookupStatus = HttpStatusCode.OK; handler.WrongCorrelation = true;
            await api.SendAsync(HttpMethod.Post, Retry(s, result.Membership.MembershipId), new { version = 0 }, s.Admin, HttpStatusCode.Conflict);
            await using (var verify = db.OpenContext()) { Assert.Null((await verify.Memberships.SingleAsync()).BillingInvoiceId); Assert.Null((await verify.Memberships.SingleAsync()).ActivatedAt); }
            handler.WrongCorrelation = false;
            var before = handler.Requests.Count;
            var recovery = await api.PostAsync<MembershipInvoiceResult>(Retry(s, result.Membership.MembershipId), new { version = 0 }, s.Admin);
            Assert.Equal(before, handler.Requests.Count); Assert.Equal(handler.InvoiceId, recovery.Membership.BillingInvoiceId);
        }
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ApprovalAndRetry_AuthorizationIsolationMassAssignmentAndStaleVersionsAreEnforced()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { TimeoutCreate = true }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        var path = s.Review(app.Application.ApplicationId) + "/approve"; var input = Input(tier, app.Application, DateTimeOffset.UtcNow.AddDays(2));
        foreach (var token in new[] { s.OtherAdmin, s.Owner, s.SuperAdmin, s.Custom, s.UnitStaff }) await api.SendAsync(HttpMethod.Post, path, input, token, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, s.OtherCatalog + "/membership-applications/" + app.Application.ApplicationId + "/approve", input, s.OtherAdmin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, path, new { version = 0, approvedTierId = tier.TierId }, s.Admin, HttpStatusCode.Conflict);
        foreach (var extra in new[] { "billingInvoiceId", "amount", "currency", "status", "paymentStatus", "provider" })
        {
            var body = new Dictionary<string, object?> { ["version"] = app.Application.Version, ["approvedTierId"] = tier.TierId, [extra] = "caller-controlled" };
            await api.SendAsync(HttpMethod.Post, path, body, s.Admin, HttpStatusCode.BadRequest);
        }
        using (var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(input) })
        { request.Headers.Add("X-Role", "ASSOCIATION_ADMIN"); request.Headers.Add("X-Tenant", s.Tenant.ToString()); using var response = await api.Client.SendAsync(request); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); }
        var result = await Approve(api, s, tier, app.Application, DateTimeOffset.UtcNow.AddDays(2)); var retry = Retry(s, result.Membership.MembershipId);
        foreach (var token in new[] { s.OtherAdmin, s.Owner, s.SuperAdmin, s.Custom }) await api.SendAsync(HttpMethod.Post, retry, new { version = 0 }, token, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, s.OtherCatalog + "/memberships/" + result.Membership.MembershipId + "/billing-invoice/retry", new { version = 0 }, s.OtherAdmin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, retry, new { version = 0, invoiceId = Guid.NewGuid() }, s.Admin, HttpStatusCode.BadRequest);
        await using (var edit = db.OpenContext()) { var member = await edit.Memberships.SingleAsync(); member.UpdatedAt = DateTimeOffset.UtcNow; edit.Entry(member).Property(x => x.Version).IsModified = true; await edit.SaveChangesAsync(); }
        await api.SendAsync(HttpMethod.Post, retry, new { version = 0 }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Patch, s.Catalog + "/memberships/" + result.Membership.MembershipId, new { status = "ACTIVE" }, s.Owner, HttpStatusCode.MethodNotAllowed);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ApprovalRevalidatesRequiredSnapshotEvidence_CompanyAndApprovedTier()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { RuleCount = 1 }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        var path = s.Review(app.Application.ApplicationId) + "/approve";
        var foreign = await s.TierAsync(api, otherTenant: true);
        await api.SendAsync(HttpMethod.Post, path, Input(foreign, app.Application), s.Admin, HttpStatusCode.NotFound);
        var substitution = await s.TierAsync(api, "SUBSTITUTION");
        Assert.Contains("APPROVED_TIER_MISMATCH", await api.SendAsync(HttpMethod.Post, path, Input(substitution, app.Application), s.Admin, HttpStatusCode.Conflict));
        await api.PostAsync<MembershipTier>(s.Catalog + "/membership-tiers/" + tier.TierId + "/deactivate", new { }, s.Admin);
        await api.SendAsync(HttpMethod.Post, path, Input(tier, app.Application), s.Admin, HttpStatusCode.Conflict);
        await api.PostAsync<MembershipTier>(s.Catalog + "/membership-tiers/" + tier.TierId + "/activate", new { }, s.Admin);
        Guid requirement; var definition = await s.RequirementAsync(api, "REQUIRED", "INFORMATION");
        await using (var edit = db.OpenContext())
        {
            var company = await edit.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId); company.Status = CompanyStatus.SUSPENDED; await edit.SaveChangesAsync();
        }
        await api.SendAsync(HttpMethod.Post, path, Input(tier, app.Application), s.Admin, HttpStatusCode.Conflict);
        await using (var edit = db.OpenContext())
        {
            (await edit.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId)).Status = CompanyStatus.ACTIVE;
            var snapshot = new MembershipApplicationRequirement { ApplicationRequirementId = Guid.NewGuid(), ApplicationId = app.Application.ApplicationId,
                RequirementId = definition.MembershipRequirementId, RequirementCodeSnapshot = "REQUIRED", RequirementNameSnapshot = "Evidence",
                RequirementTypeSnapshot = RequirementType.INFORMATION, IsRequiredSnapshot = true, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
            requirement = snapshot.ApplicationRequirementId; edit.Add(snapshot); await edit.SaveChangesAsync();
        }
        Assert.Contains("REQUIRED_INFORMATION_MISSING", await api.SendAsync(HttpMethod.Post, path, Input(tier, app.Application), s.Admin, HttpStatusCode.Conflict));
        await using (var edit = db.OpenContext()) { var snap = await edit.MembershipApplicationRequirements.SingleAsync(); snap.RequirementTypeSnapshot = RequirementType.DOCUMENT; await edit.SaveChangesAsync(); }
        Assert.Contains("REQUIRED_DOCUMENT_MISSING", await api.SendAsync(HttpMethod.Post, path, Input(tier, app.Application), s.Admin, HttpStatusCode.Conflict));
        await using (var edit = db.OpenContext())
        {
            edit.Add(new MembershipApplicationDocument { DocumentId = Guid.NewGuid(), ApplicationId = app.Application.ApplicationId, ApplicationRequirementId = requirement,
                DocumentType = "EVIDENCE", FileName = "evidence.pdf", ObjectKey = "objects/evidence", ChecksumSha256 = new string('a', 64), UploadedAt = DateTimeOffset.UtcNow }); await edit.SaveChangesAsync();
        }
        Assert.Contains("INVALID_DOCUMENT_OBJECT_KEY", await api.SendAsync(HttpMethod.Post, path, Input(tier, app.Application), s.Admin, HttpStatusCode.BadRequest));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task InvitationLinkedApplicationApproval_PreservesTraceabilityAndUsesApplicationFeeIdentity()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var s = new MembershipScenario(); await s.SeedAsync(db, api); var tier = await s.TierAsync(api);
        var invitation = await api.PostAsync<MembershipInvitationView>(s.Catalog + "/membership-invitations", new { companyId = s.Company.CompanyId, proposedTierId = tier.TierId }, s.Admin, HttpStatusCode.Created);
        var accepted = await api.PostAsync<InvitationAcceptanceView>("/api/companies/" + s.Company.CompanyId + "/membership-invitations/" + invitation.Invitation.InvitationId + "/accept", new { }, s.Owner);
        await using (var verify = db.OpenContext()) Assert.Empty(await verify.Memberships.ToArrayAsync());
        var app = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(accepted.Application.Application.ApplicationId) + "/submit", new { version = 0 }, s.Owner);
        var result = await Approve(api, s, tier, app.Application, DateTimeOffset.UtcNow.AddDays(2));
        Assert.Equal(invitation.Invitation.InvitationId, result.Application.InvitationId); Assert.Equal(MembershipSourceType.APPLICATION, result.Membership.SourceType);
        Assert.Equal(result.Application.ApplicationId, result.Membership.SourceId); Assert.Equal(result.Application.ApplicationId, Assert.Single(handler.Requests).MembershipFeeObligationId);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ConcurrentApprovals_CommitOneMembershipAndOneDecisionOnly()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { RuleCount = 1 }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        async Task<HttpStatusCode> Send()
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, s.Review(app.Application.ApplicationId) + "/approve") { Content = JsonContent.Create(Input(tier, app.Application, DateTimeOffset.UtcNow.AddDays(2))) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", s.Admin); using var response = await api.Client.SendAsync(request); return response.StatusCode;
        }
        var results = await Task.WhenAll(Send(), Send()); Assert.Single(results, x => x == HttpStatusCode.OK); Assert.Single(results, x => x == HttpStatusCode.Conflict);
        await using var verify = db.OpenContext(); Assert.Single(await verify.Memberships.ToArrayAsync()); Assert.Single(await verify.MembershipHistories.ToArrayAsync());
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task PaidEvent_IsAtomicInboxActivation_IdempotentUnderConcurrentSameAndDistinctEventIds()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling(); using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        var result = await Approve(api, s, tier, app.Application, DateTimeOffset.UtcNow.AddDays(2)); var message = Event(result.Membership); handler.InvoiceStatus = "PAID"; handler.LookupStatus = HttpStatusCode.OK;
        var results = await Task.WhenAll(Handle(db, billing, message), Handle(db, billing, message), Handle(db, billing, message with { EventId = Guid.NewGuid() }));
        Assert.All(results, x => Assert.True(x.Processed)); Assert.Single(results, x => x.Duplicate);
        await using var verify = db.OpenContext(); var member = await verify.Memberships.SingleAsync();
        Assert.Equal(MembershipStatus.ACTIVE, member.Status); Assert.NotNull(member.StartsAt); Assert.NotNull(member.ActivatedAt);
        Assert.Equal(1, await verify.MembershipHistories.CountAsync(x => x.EventType == "ACTIVATED")); Assert.Equal(2, await verify.InboxMessages.CountAsync());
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
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        var approved = await Approve(api, s, tier, app.Application, DateTimeOffset.UtcNow.AddDays(1)); var message = Event(approved.Membership); handler.InvoiceStatus = "PAID"; handler.LookupStatus = HttpStatusCode.OK;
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
        foreach (var status in new[] { "PARTIALLY_PAID", "ISSUED", "OVERDUE", "VOID", "REFUNDED" }) Assert.True((await Handle(db, billing, Event(approved.Membership, status))).Processed);
        await using (var verify = db.OpenContext()) { Assert.Equal(MembershipStatus.PENDING_FEE, (await verify.Memberships.SingleAsync()).Status); Assert.Equal(0, await verify.MembershipHistories.CountAsync(x => x.EventType == "ACTIVATED")); Assert.Equal(16, await verify.InboxMessages.CountAsync(x => x.Status == InboxStatus.FAILED)); }
        handler.InvoiceStatus = "REFUNDED";
        Assert.Equal("BILLING_CURRENT_PAID_EVIDENCE_REQUIRED", (await Handle(db, billing, message)).ErrorCode);
        handler.InvoiceStatus = "PAID";
        var stale = original with { OccurredAt = approved.Membership.CreatedAt.AddMinutes(-1) };
        Assert.Equal("BILLING_EVENT_STALE_OR_FUTURE", (await Handle(db, billing, message with { EventId = Guid.NewGuid(), OccurredAt = stale.OccurredAt, Payload = JsonSerializer.Serialize(stale, BusinessApi.Json) })).ErrorCode);
        Assert.True((await Handle(db, billing, message)).Processed);
        Assert.True((await Handle(db, billing, Event(approved.Membership, "REFUNDED"))).Processed);
        await using (var verify = db.OpenContext()) Assert.Equal(MembershipStatus.ACTIVE, (await verify.Memberships.SingleAsync()).Status);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task FailedPaidCorrelation_CanRecoverAfterInvoiceReferenceExists_AndStaleWritesCannotOverwriteActivation()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { TimeoutCreate = true }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, tier, app) = await Prepare(db, api);
        var approved = await Approve(api, s, tier, app.Application, DateTimeOffset.UtcNow.AddDays(1));
        var message = Event(WithInvoice(approved.Membership, handler.InvoiceId));
        Assert.False((await Handle(db, billing, message)).Processed);
        handler.TimeoutCreate = false; handler.LookupStatus = HttpStatusCode.OK;
        var recovery = await api.PostAsync<MembershipInvoiceResult>(Retry(s, approved.Membership.MembershipId), new { version = 0 }, s.Admin);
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
        await using var database = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { RuleCount = 1 }; using var billing = handler.Client();
        await using var api = new BusinessApi(database, billing: billing); var (s, tier, app) = await Prepare(database, api);
        await using var basis = database.OpenContext();
        var options = new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(basis.Database.GetConnectionString()).AddInterceptors(new FailAfterSave()).Options;
        await using (var failing = new CompanyMembershipDbContext(options))
        {
            var store = new CompanyStore(failing);
            var service = new MembershipApprovalService(store, new ScopedActor(s.ReviewerId, s.Tenant), TimeProvider.System, billing, TestDocuments.Shared,
                new MembershipQuotaGuard(store, new ControlledMembershipQuota()));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApproveAsync(s.Tenant, app.Application.ApplicationId,
                new MembershipApprovalInput { Version = app.Application.Version, ApprovedTierId = tier.TierId, MembershipFeeDueAt = DateTimeOffset.UtcNow.AddDays(2) }, default));
        }
        await using (var verify = database.OpenContext())
        { Assert.Empty(await verify.Memberships.ToArrayAsync()); Assert.Empty(await verify.MembershipHistories.ToArrayAsync()); Assert.Empty(await verify.OutboxMessages.ToArrayAsync()); Assert.Equal(MembershipApplicationStatus.SUBMITTED, (await verify.MembershipApplications.SingleAsync()).Status); }
        handler.RuleCount = 1;
        var approved = await Approve(api, s, tier, app.Application, DateTimeOffset.UtcNow.AddDays(1)); var message = Event(approved.Membership); handler.InvoiceStatus = "PAID"; handler.LookupStatus = HttpStatusCode.OK;
        await using (var failing = new CompanyMembershipDbContext(options))
            await Assert.ThrowsAsync<InvalidOperationException>(() => new BillingInvoiceStatusHandler(new CompanyStore(failing), TimeProvider.System, billing).HandleVerifiedBillingAsync(message, default));
        await using (var verify = database.OpenContext())
        {
            Assert.Equal(MembershipStatus.PENDING_FEE, (await verify.Memberships.SingleAsync()).Status); Assert.Empty(await verify.InboxMessages.ToArrayAsync());
            Assert.Equal(0, await verify.MembershipHistories.CountAsync(x => x.EventType == "ACTIVATED")); Assert.Equal(0, await verify.OutboxMessages.CountAsync(x => x.EventType == "company.membership.activated.v1"));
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
