using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Identity;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;
namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class InvitationWorkflowTests(PostgreSqlFixture fixture)
{
    private static string Association(MembershipScenario s) => s.Catalog + "/membership-invitations";
    private static string Business(MembershipScenario s) => "/api/companies/" + s.Company.CompanyId + "/membership-invitations";
    private static async Task<MembershipScenario> Arrange(TestDatabase database, BusinessApi api)
    { var scenario = new MembershipScenario(); await scenario.SeedAsync(database, api); return scenario; }
    private static Task<MembershipInvitationView> Invite(BusinessApi api, MembershipScenario s, Guid? tier = null, DateTimeOffset? expiry = null) =>
        api.PostAsync<MembershipInvitationView>(Association(s), new { companyId = s.Company.CompanyId, proposedTierId = tier, expiresAt = expiry }, s.Admin, HttpStatusCode.Created);

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Acceptance_CreatesExactLinkedDraft_AtAcceptanceSnapshots_AndReusesPhase3Workflow()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); var tier = await s.TierAsync(api);
        var old = await s.RequirementAsync(api, "OLD", "DOCUMENT");
        var invitation = await Invite(api, s, tier.TierId);
        Assert.Equal(s.ReviewerId, invitation.Invitation.InvitedByAccountId);
        Assert.Null(invitation.Invitation.ExpiresAt);
        await api.PostAsync<MembershipRequirement>(s.Catalog + "/membership-requirements/" + old.MembershipRequirementId + "/deactivate", new { version = 0 }, s.Admin);
        var current = await s.RequirementAsync(api, "NEW", "INFORMATION");
        await s.RequirementAsync(api, "FOREIGN", "DOCUMENT", otherTenant: true);
        var direct = await s.CreateAsync(api);
        Assert.Null(direct.Application.InvitationId);
        var id = invitation.Invitation.InvitationId; var responsePath = Business(s) + "/" + id;
        var accepted = await api.PostAsync<InvitationAcceptanceView>(responsePath + "/accept", new { }, s.Owner);
        Assert.Equal(MembershipInvitationStatus.ACCEPTED, accepted.Invitation.Invitation.Status);
        Assert.Equal(s.ApplicantId, accepted.Invitation.Invitation.RespondedByAccountId);
        Assert.NotNull(accepted.Invitation.Invitation.RespondedAt);
        var application = accepted.Application; var app = application.Application;
        Assert.Equal(id, app.InvitationId); Assert.Equal(s.Company.CompanyId, app.CompanyId); Assert.Equal(s.Tenant, app.TenantId);
        Assert.Equal(tier.TierId, app.RequestedTierId); Assert.Equal(s.ApplicantId, app.SubmittedByAccountId);
        Assert.Equal(MembershipApplicationStatus.DRAFT, app.Status); Assert.Equal(0, app.Version);
        Assert.Null(app.ApprovedTierId); Assert.Null(app.SubmittedAt); Assert.Null(app.ReviewedAt); Assert.Null(app.ReviewedByAccountId); Assert.Null(app.DecisionReason);
        var snapshot = Assert.Single(application.Requirements);
        Assert.Equal(current.MembershipRequirementId, snapshot.RequirementId); Assert.Equal("NEW", snapshot.RequirementCodeSnapshot);
        await api.SendAsync(HttpMethod.Post, responsePath + "/accept", new { }, s.Owner, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, responsePath + "/decline", new { }, s.Owner, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, Association(s) + "/" + id + "/cancel", new { }, s.Admin, HttpStatusCode.Conflict);
        var path = MembershipScenario.Application(app.ApplicationId);
        await api.SendAsync(HttpMethod.Put, path, new { version = 0, invitationId = Guid.NewGuid() }, s.Owner, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Post, path + "/submit", new { version = 0 }, s.Owner, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Put, path + "/requirements/" + snapshot.ApplicationRequirementId + "/response", new { version = 0, responseText = "Evidence" }, s.Owner, HttpStatusCode.OK);
        application = await api.PostAsync<MembershipApplicationView>(path + "/submit", new { version = 1 }, s.Owner);
        var more = await api.PostAsync<MembershipInformationRequest>(s.Review(app.ApplicationId) + "/request-more-info", new { version = application.Application.Version, message = "More detail" }, s.Admin);
        await api.PostAsync<MembershipInformationRequest>(path + "/information-requests/" + more.InformationRequestId + "/respond", new { version = await s.VersionAsync(api, app.ApplicationId), responseMessage = "Details provided" }, s.Owner);
        application = await api.PostAsync<MembershipApplicationView>(path + "/resubmit", new { version = await s.VersionAsync(api, app.ApplicationId) }, s.Owner);
        application = await api.PostAsync<MembershipApplicationView>(s.Review(app.ApplicationId) + "/reject", new { version = application.Application.Version, reason = "Evidence rejected" }, s.Admin);
        Assert.Equal(id, application.Application.InvitationId);
        Assert.Equal(MembershipApplicationStatus.REJECTED, application.Application.Status);
        await using var db = database.OpenContext();
        Assert.Equal(2, await db.MembershipApplications.CountAsync());
        Assert.Single(await db.MembershipApplications.Where(x => x.InvitationId == id).ToArrayAsync());
        Assert.Empty(await db.Memberships.ToArrayAsync()); Assert.All(await db.OutboxMessages.ToArrayAsync(), x => Assert.Equal(MembershipInvitationDelivery.EventType, x.EventType));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task CreationAndAcceptance_ValidateCompanyTierAndExpiry_WithoutDefaultOrDuplicatePolicy()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); var tier = await s.TierAsync(api); var foreign = await s.TierAsync(api, otherTenant: true);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = Guid.NewGuid() }, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = Guid.Empty }, s.Admin, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = s.Company.CompanyId, proposedTierId = foreign.TierId }, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = s.Company.CompanyId, expiresAt = DateTimeOffset.UtcNow.AddMinutes(-1) }, s.Admin, HttpStatusCode.BadRequest);
        var tierInvitation = await Invite(api, s, tier.TierId);
        await api.PostAsync<MembershipTier>(s.Catalog + "/membership-tiers/" + tier.TierId + "/deactivate", new { }, s.Admin);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = s.Company.CompanyId, proposedTierId = tier.TierId }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, Business(s) + "/" + tierInvitation.Invitation.InvitationId + "/accept", new { }, s.Owner, HttpStatusCode.Conflict);
        foreach (var status in Enum.GetValues<CompanyStatus>().Where(x => x != CompanyStatus.ACTIVE))
        {
            await using var db = database.OpenContext();
            var company = await db.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId); company.Status = status; await db.SaveChangesAsync();
            await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = company.CompanyId }, s.Admin, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Post, Business(s) + "/" + tierInvitation.Invitation.InvitationId + "/accept", new { }, s.Owner, HttpStatusCode.Conflict);
        }
        await using (var db = database.OpenContext())
        { var company = await db.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId); company.Status = CompanyStatus.ACTIVE; await db.SaveChangesAsync(); }
        var first = await Invite(api, s); var second = await Invite(api, s, expiry: DateTimeOffset.UtcNow.AddHours(1));
        Assert.Null(first.Invitation.ProposedTierId); Assert.Null(first.Invitation.ExpiresAt);
        Assert.NotNull(second.Invitation.ExpiresAt); Assert.NotEqual(first.Invitation.InvitationId, second.Invitation.InvitationId);
        var accepted = await api.PostAsync<InvitationAcceptanceView>(Business(s) + "/" + first.Invitation.InvitationId + "/accept", new { }, s.Owner);
        Assert.Null(accepted.Application.Application.RequestedTierId);
        await using var verify = database.OpenContext();
        Assert.Equal(MembershipInvitationStatus.PENDING, (await verify.MembershipInvitations.SingleAsync(x => x.InvitationId == tierInvitation.Invitation.InvitationId)).Status);
        Assert.Single(await verify.MembershipApplications.ToArrayAsync()); Assert.Empty(await verify.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task DeclineCancelAndEffectiveExpiry_PreserveTerminalStates_AndExpiryCommitsDespite409()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var declined = await Invite(api, s); var cancelled = await Invite(api, s);
        var d = declined.Invitation.InvitationId; var c = cancelled.Invitation.InvitationId;
        declined = await api.PostAsync<MembershipInvitationView>(Business(s) + "/" + d + "/decline", new { }, s.Owner);
        Assert.Equal(MembershipInvitationStatus.DECLINED, declined.Invitation.Status); Assert.Equal(s.ApplicantId, declined.Invitation.RespondedByAccountId); Assert.NotNull(declined.Invitation.RespondedAt);
        cancelled = await api.PostAsync<MembershipInvitationView>(Association(s) + "/" + c + "/cancel", new { }, s.Admin);
        Assert.Equal(MembershipInvitationStatus.CANCELLED, cancelled.Invitation.Status); Assert.Null(cancelled.Invitation.RespondedAt);
        foreach (var id in new[] { c, d })
        {
            await api.SendAsync(HttpMethod.Post, Business(s) + "/" + id + "/accept", new { }, s.Owner, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Post, Business(s) + "/" + id + "/decline", new { }, s.Owner, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Post, Association(s) + "/" + id + "/cancel", new { }, s.Admin, HttpStatusCode.Conflict);
        }
        foreach (var command in new[] { "accept", "decline", "cancel" })
        {
            var expired = await Invite(api, s, expiry: DateTimeOffset.UtcNow.AddHours(1)); var id = expired.Invitation.InvitationId;
            await using (var db = database.OpenContext())
            { var tracked = await db.MembershipInvitations.SingleAsync(x => x.InvitationId == id); tracked.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1); await db.SaveChangesAsync(); }
            var view = await api.GetAsync<MembershipInvitationView>(Business(s) + "/" + id, s.Owner);
            Assert.Equal(MembershipInvitationStatus.PENDING, view.Invitation.Status); Assert.Equal(MembershipInvitationStatus.EXPIRED, view.EffectiveStatus);
            Assert.Contains((await api.GetAsync<MembershipPage<MembershipInvitationView>>(Business(s) + "?status=EXPIRED", s.Owner)).Items, x => x.Invitation.InvitationId == id);
            Assert.DoesNotContain((await api.GetAsync<MembershipPage<MembershipInvitationView>>(Business(s) + "?status=PENDING", s.Owner)).Items, x => x.Invitation.InvitationId == id);
            var result = await api.SendAsync(HttpMethod.Post, (command == "cancel" ? Association(s) : Business(s)) + "/" + id + "/" + command, null, command == "cancel" ? s.Admin : s.Owner, HttpStatusCode.Conflict);
            Assert.Contains("INVITATION_EXPIRED", result);
            await using var verify = database.OpenContext();
            var persisted = await verify.MembershipInvitations.SingleAsync(x => x.InvitationId == id);
            Assert.Equal(MembershipInvitationStatus.EXPIRED, persisted.Status); Assert.Null(persisted.RespondedAt); Assert.Null(persisted.RespondedByAccountId);
        }
        await using var final = database.OpenContext();
        Assert.Empty(await final.MembershipApplications.ToArrayAsync()); Assert.Empty(await final.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task InvitationAuthorization_IsScoped_RejectsMassAssignment_AndIamFailureDoesNotMutate()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); var invitation = await Invite(api, s); var id = invitation.Invitation.InvitationId;
        Assert.Single((await api.GetAsync<MembershipPage<MembershipInvitationView>>(Association(s), s.Admin)).Items);
        Assert.Single((await api.GetAsync<MembershipPage<MembershipInvitationView>>(Business(s), s.Owner)).Items);
        await api.GetAsync<MembershipInvitationView>(Association(s) + "/" + id, s.Admin);
        await api.GetAsync<MembershipInvitationView>(Business(s) + "/" + id, s.Owner);
        foreach (var token in new[] { s.SuperAdmin, s.Custom, s.UnitStaff, s.Owner })
        {
            await api.SendAsync(HttpMethod.Get, Association(s), null, token, HttpStatusCode.Forbidden);
            await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = s.Company.CompanyId }, token, HttpStatusCode.Forbidden);
            await api.SendAsync(HttpMethod.Post, Association(s) + "/" + id + "/cancel", new { }, token, HttpStatusCode.Forbidden);
        }
        foreach (var token in new[] { s.SuperAdmin, s.Custom, s.Admin, s.OtherOwner })
        {
            await api.SendAsync(HttpMethod.Get, Business(s), null, token, HttpStatusCode.Forbidden);
            await api.SendAsync(HttpMethod.Post, Business(s) + "/" + id + "/accept", new { }, token, HttpStatusCode.Forbidden);
            await api.SendAsync(HttpMethod.Post, Business(s) + "/" + id + "/decline", new { }, token, HttpStatusCode.Forbidden);
        }
        await api.SendAsync(HttpMethod.Get, Association(s), null, null, HttpStatusCode.Unauthorized);
        await api.SendAsync(HttpMethod.Get, s.OtherCatalog + "/membership-invitations", null, s.Admin, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, s.OtherCatalog + "/membership-invitations/" + id, null, s.OtherAdmin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, s.OtherCatalog + "/membership-invitations/" + id + "/cancel", new { }, s.OtherAdmin, HttpStatusCode.NotFound);
        var otherCompany = "/api/companies/" + s.OtherCompany.CompanyId + "/membership-invitations/" + id;
        await api.SendAsync(HttpMethod.Get, otherCompany, null, s.OtherOwner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, otherCompany + "/accept", new { }, s.OtherOwner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, otherCompany + "/decline", new { }, s.OtherOwner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Get, Association(s) + "?pageSize=101", null, s.Admin, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Get, Business(s) + "?status=INVALID", null, s.Owner, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = s.Company.CompanyId, invitedByAccountId = s.ApplicantId, status = "ACCEPTED" }, s.Admin, HttpStatusCode.BadRequest);
        foreach (var command in new[] { "accept", "decline" })
            await api.SendAsync(HttpMethod.Post, Business(s) + "/" + id + "/" + command, new { respondedByAccountId = Guid.NewGuid(), status = "ACCEPTED" }, s.Owner, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Post, Association(s) + "/" + id + "/cancel", new { status = "CANCELLED" }, s.Admin, HttpStatusCode.BadRequest);
        api.Iam.Unavailable = true;
        await api.SendAsync(HttpMethod.Post, Business(s) + "/" + id + "/accept", new { }, s.Owner, HttpStatusCode.ServiceUnavailable);
        await api.SendAsync(HttpMethod.Get, Association(s), null, s.Admin, HttpStatusCode.ServiceUnavailable);
        await using var db = database.OpenContext(); Assert.Equal(MembershipInvitationStatus.PENDING, (await db.MembershipInvitations.SingleAsync()).Status);
        Assert.Empty(await db.MembershipApplications.ToArrayAsync()); Assert.Empty(await db.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task CompetingAccepts_AndAcceptVersusCancel_CommitOneTerminalDecision()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); await s.RequirementAsync(api, "INFO", "INFORMATION");
        async Task<HttpStatusCode> Send(string path, string token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new { }) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await api.Client.SendAsync(request); return response.StatusCode;
        }
        var invitation = await Invite(api, s); var id = invitation.Invitation.InvitationId;
        var results = await Task.WhenAll(Send(Business(s) + "/" + id + "/accept", s.Owner), Send(Business(s) + "/" + id + "/accept", s.Owner));
        Assert.Equal(1, results.Count(x => x == HttpStatusCode.OK)); Assert.Equal(1, results.Count(x => x == HttpStatusCode.Conflict));
        await using (var db = database.OpenContext())
        {
            Assert.Equal(MembershipInvitationStatus.ACCEPTED, (await db.MembershipInvitations.SingleAsync()).Status);
            var app = Assert.Single(await db.MembershipApplications.ToArrayAsync()); Assert.Equal(id, app.InvitationId);
            Assert.Single(await db.MembershipApplicationRequirements.ToArrayAsync()); Assert.Empty(await db.Memberships.ToArrayAsync());
        }
        invitation = await Invite(api, s); id = invitation.Invitation.InvitationId;
        results = await Task.WhenAll(Send(Business(s) + "/" + id + "/accept", s.Owner), Send(Association(s) + "/" + id + "/cancel", s.Admin));
        Assert.Equal(1, results.Count(x => x == HttpStatusCode.OK)); Assert.Equal(1, results.Count(x => x == HttpStatusCode.Conflict));
        await using var final = database.OpenContext();
        var state = (await final.MembershipInvitations.SingleAsync(x => x.InvitationId == id)).Status;
        Assert.True(state is MembershipInvitationStatus.ACCEPTED or MembershipInvitationStatus.CANCELLED);
        Assert.Equal(state == MembershipInvitationStatus.ACCEPTED ? 1 : 0, await final.MembershipApplications.CountAsync(x => x.InvitationId == id));
        Assert.Empty(await final.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task AcceptanceFailureAfterSqlSave_RollsBackInvitationApplicationAndSnapshotsTogether()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); await s.RequirementAsync(api, "INFO", "INFORMATION");
        var invitation = await Invite(api, s); var id = invitation.Invitation.InvitationId;
        using var source = database.OpenContext();
        var options = new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(source.Database.GetConnectionString()).AddInterceptors(new FailAfterSave()).Options;
        await using (var db = new CompanyMembershipDbContext(options))
        {
            var store = new CompanyStore(db); var actor = new Owner(s.ApplicantId);
            var applications = new MembershipApplicationService(store, actor, TimeProvider.System, new UnverifiedTargetTenantValidation(), TestDocuments.Shared);
            var service = new MembershipInvitationService(store, actor, TimeProvider.System, applications, new TestOwnerLookup(), new TestInvitationDelivery());
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.AcceptAsync(s.Company.CompanyId, id, default));
        }
        await using var verify = database.OpenContext();
        var persisted = await verify.MembershipInvitations.SingleAsync();
        Assert.Equal(MembershipInvitationStatus.PENDING, persisted.Status); Assert.Null(persisted.RespondedByAccountId); Assert.Null(persisted.RespondedAt);
        Assert.Empty(await verify.MembershipApplications.ToArrayAsync()); Assert.Empty(await verify.MembershipApplicationRequirements.ToArrayAsync());
        Assert.Empty(await verify.Memberships.ToArrayAsync());
    }
    private sealed class Owner(Guid account) : IBusinessActor
    {
        public Guid AccountId => account;
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task AssociationAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class FailAfterSave : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Controlled failure after SQL writes before transaction commit.");
    }
}
