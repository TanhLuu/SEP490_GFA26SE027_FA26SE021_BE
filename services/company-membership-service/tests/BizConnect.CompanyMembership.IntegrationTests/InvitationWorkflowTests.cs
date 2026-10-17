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
    private static Task<MembershipInvitationView> Invite(BusinessApi api, MembershipScenario s, Guid? package = null, DateTimeOffset? expiry = null) =>
        api.PostAsync<MembershipInvitationView>(Association(s), new { companyId = s.Company.CompanyId, proposedPackageId = package, expiresAt = expiry }, s.Admin, HttpStatusCode.Created);

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task AcceptanceCreatesLinkedJoinRequestUsingSaApprovedDossier()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var invitation = await Invite(api, s); var id = invitation.Invitation.InvitationId;
        var accepted = await api.PostAsync<InvitationAcceptanceView>(Business(s) + "/" + id + "/accept", new { }, s.Owner);
        var app = accepted.Application.Application;
        Assert.Equal(id, app.InvitationId); Assert.Equal(MembershipApplicationStatus.SUBMITTED, app.Status);
        Assert.Equal(BusinessRegistrationStatus.APPROVED, accepted.Application.ApprovedBusinessRegistration!.Status);
        Assert.NotNull(accepted.Application.ApprovedBusinessRegistration);
        var submitted = accepted.Application;
        var rejected = await api.PostAsync<MembershipApplicationView>(s.Review(app.ApplicationId) + "/reject", new { version = submitted.Application.Version, reason = "Membership criteria" }, s.Admin);
        Assert.Equal(id, rejected.Application.InvitationId); Assert.Equal(CompanyStatus.ACTIVE, rejected.Company.Status);
        await using var db = database.OpenContext(); Assert.Empty(await db.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task CreationAndAcceptance_ValidateCompanyPackageAndExpiry_WithoutDefaultOrDuplicatePolicy()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); var package = await s.PackageAsync(api); var foreign = await s.PackageAsync(api, otherTenant: true);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = Guid.NewGuid() }, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = Guid.Empty }, s.Admin, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = s.Company.CompanyId, proposedPackageId = foreign.PackageId }, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = s.Company.CompanyId, expiresAt = DateTimeOffset.UtcNow.AddMinutes(-1) }, s.Admin, HttpStatusCode.BadRequest);
        var packageInvitation = await Invite(api, s, package.PackageId);
        await api.PostAsync<MembershipPackage>(s.Catalog + "/membership-packages/" + package.PackageId + "/deactivate", new { }, s.Admin);
        await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = s.Company.CompanyId, proposedPackageId = package.PackageId }, s.Admin, HttpStatusCode.Conflict);
        foreach (var status in Enum.GetValues<CompanyStatus>().Where(x => x != CompanyStatus.ACTIVE))
        {
            await using var db = database.OpenContext();
            var company = await db.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId); company.Status = status; await db.SaveChangesAsync();
            await api.SendAsync(HttpMethod.Post, Association(s), new { companyId = company.CompanyId }, s.Admin, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Post, Business(s) + "/" + packageInvitation.Invitation.InvitationId + "/accept", new { }, s.Owner, HttpStatusCode.Conflict);
        }
        await using (var db = database.OpenContext())
        { var company = await db.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId); company.Status = CompanyStatus.ACTIVE; await db.SaveChangesAsync(); }
        var recommended = await api.PostAsync<InvitationAcceptanceView>(Business(s) + "/" + packageInvitation.Invitation.InvitationId + "/accept", new { }, s.Owner);
        var first = await Invite(api, s); var second = await Invite(api, s, expiry: DateTimeOffset.UtcNow.AddHours(1));
        Assert.Null(first.Invitation.ProposedPackageId); Assert.Null(first.Invitation.ExpiresAt);
        Assert.NotNull(second.Invitation.ExpiresAt); Assert.NotEqual(first.Invitation.InvitationId, second.Invitation.InvitationId);
        await api.SendAsync(HttpMethod.Post, Business(s) + "/" + first.Invitation.InvitationId + "/accept", new { }, s.Owner, HttpStatusCode.Conflict);
        await using var verify = database.OpenContext();
        Assert.Equal(MembershipInvitationStatus.ACCEPTED, (await verify.MembershipInvitations.SingleAsync(x => x.InvitationId == packageInvitation.Invitation.InvitationId)).Status);
        Assert.Equal(1, await verify.MembershipApplications.CountAsync()); Assert.Empty(await verify.Memberships.ToArrayAsync());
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
            var view = Assert.Single((await api.GetAsync<MembershipPage<MembershipInvitationView>>(Business(s) + "?status=EXPIRED", s.Owner)).Items,
                x => x.Invitation.InvitationId == id);
            Assert.Equal(MembershipInvitationStatus.PENDING, view.Invitation.Status); Assert.Equal(MembershipInvitationStatus.EXPIRED, view.EffectiveStatus);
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
        Assert.Empty((await api.GetAsync<MembershipPage<MembershipInvitationView>>("/api/companies/" + s.OtherCompany.CompanyId + "/membership-invitations", s.OtherOwner)).Items);
        foreach (var token in new[] { s.SuperAdmin, s.Custom, s.Owner })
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
        await api.SendAsync(HttpMethod.Post, s.OtherCatalog + "/membership-invitations/" + id + "/cancel", new { }, s.OtherAdmin, HttpStatusCode.NotFound);
        var otherCompany = "/api/companies/" + s.OtherCompany.CompanyId + "/membership-invitations/" + id;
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
        var s = await Arrange(database, api);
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
            Assert.Empty(await db.Memberships.ToArrayAsync());
        }
        await using (var cleanup = database.OpenContext())
        {
            var previous = await cleanup.MembershipApplications.SingleAsync();
            previous.Status = MembershipApplicationStatus.REJECTED;
            await cleanup.SaveChangesAsync();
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
    public async Task AcceptanceFailureAfterSqlSaveRollsBackInvitationAndJoinRequest()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var invitation = await Invite(api, s); var id = invitation.Invitation.InvitationId;
        using var source = database.OpenContext();
        var options = new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(source.Database.GetConnectionString()).AddInterceptors(new FailAfterSave()).Options;
        await using (var db = new CompanyMembershipDbContext(options))
        {
            var store = new CompanyStore(db); var actor = new Owner(s.ApplicantId);
            var applications = new MembershipApplicationService(store, actor, TimeProvider.System, new VerifiedTargetTenantForInvitationTest(), TestDocuments.Shared);
            var service = new MembershipInvitationService(store, actor, TimeProvider.System, applications, new TestOwnerLookup(), new TestInvitationDelivery());
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.AcceptAsync(s.Company.CompanyId, id, default));
        }
        await using var verify = database.OpenContext();
        var persisted = await verify.MembershipInvitations.SingleAsync();
        Assert.Equal(MembershipInvitationStatus.PENDING, persisted.Status); Assert.Null(persisted.RespondedByAccountId); Assert.Null(persisted.RespondedAt);
        Assert.Empty(await verify.MembershipApplications.ToArrayAsync());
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

internal sealed class VerifiedTargetTenantForInvitationTest : ITargetTenantValidation
{ public Task<TargetTenantState> ValidateAsync(Guid id, CancellationToken ct) => Task.FromResult(TargetTenantState.ACTIVE); }
