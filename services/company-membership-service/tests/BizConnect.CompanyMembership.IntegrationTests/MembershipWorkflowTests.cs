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
public sealed class MembershipWorkflowTests(PostgreSqlFixture fixture)
{
    private static async Task<MembershipScenario> Arrange(TestDatabase database, BusinessApi api)
    { var scenario = new MembershipScenario(); await scenario.SeedAsync(database, api); return scenario; }
    private static object Document(long version, Guid? requirement = null) => new { version, applicationRequirementId = requirement,
        documentType = "EVIDENCE", fileName = "proof.pdf", objectKey = "membership/proof", checksumSha256 = new string('a', 64) };
    private static async Task<MembershipApplicationView> View(BusinessApi api, MembershipScenario s, Guid id) =>
        await api.GetAsync<MembershipApplicationView>(MembershipScenario.Application(id), s.Owner);

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task PackageCatalog_IsTenantScoped_Unique_Versioned_AndCycleImmutable()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var package = await s.PackageAsync(api); var foreign = await s.PackageAsync(api, otherTenant: true);
        var path = s.Catalog + "/membership-packages/" + package.PackageId;
        await api.SendAsync(HttpMethod.Put, path, new { code = "UPDATED", name = "Updated", price = 240000m, billingCycle = "MONTHLY", benefits = "Networking" }, s.Admin, HttpStatusCode.OK);
        Assert.Equal(2, (await api.GetAsync<MembershipPackage>(path, s.Admin)).CurrentVersion);
        await api.SendAsync(HttpMethod.Put, path, new { code = "UPDATED", name = "Updated", price = 240000m, billingCycle = "YEARLY" }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Get, s.Catalog + "/membership-packages/" + foreign.PackageId, null, s.Admin, HttpStatusCode.NotFound);
        var options = await api.GetAsync<MembershipOptions>(s.Options, s.Owner);
        Assert.Single(options.Packages);
        await api.SendAsync(HttpMethod.Post, s.Catalog + "/membership-requirements", new { code = "RETIRED" }, s.Admin, HttpStatusCode.NotFound);
        await api.PostAsync<MembershipPackage>(path + "/deactivate", new { }, s.Admin);
        Assert.Empty((await api.GetAsync<MembershipOptions>(s.Options, s.Owner)).Packages);
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task DraftUsesSaApprovedDossierWithoutTenantSnapshots()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var first = await s.CreateAsync(api); var second = await s.CreateAsync(api, tenantId: s.OtherTenant);
        Assert.NotNull(first.ApprovedBusinessRegistration); Assert.NotNull(second.ApprovedBusinessRegistration);
        Assert.Equal(MembershipApplicationStatus.DRAFT, first.Application.Status);
        Assert.Equal(BusinessRegistrationStatus.APPROVED, first.ApprovedBusinessRegistration!.Status);
        Assert.Equal(first.ApprovedBusinessRegistration.RegistrationId, second.ApprovedBusinessRegistration!.RegistrationId);
        await using var db = database.OpenContext(); Assert.Empty(await db.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task SaApprovedDossierCanSubmitAndRetiredWritersAreUnavailable()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var app = await s.CreateAsync(api); var path = MembershipScenario.Application(app.Application.ApplicationId);
        app = await api.PostAsync<MembershipApplicationView>(path + "/submit", new { version = app.Application.Version }, s.Owner);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, app.Application.Status);
        var review = await api.GetAsync<MembershipApplicationView>(s.Review(app.Application.ApplicationId), s.Admin);
        Assert.Equal(BusinessRegistrationStatus.APPROVED, review.ApprovedBusinessRegistration!.Status);
        await api.SendAsync(HttpMethod.Post, path + "/documents/upload", new { version = app.Application.Version }, s.Owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, s.Review(app.Application.ApplicationId) + "/request-more-info", new { version = app.Application.Version, message = "Retired" }, s.Admin, HttpStatusCode.NotFound);
        var accepted = await api.PostAsync<MembershipApprovalResult>(s.Review(app.Application.ApplicationId) + "/approve", new { version = app.Application.Version }, s.Admin);
        Assert.Equal(MembershipStatus.PENDING_FEE, accepted.Membership.Status); Assert.Null(accepted.Membership.BillingInvoiceId);
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task AssociationRejectsJoinWithoutChangingSaBusinessApproval()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var app = await s.CreateAsync(api); var id = app.Application.ApplicationId;
        app = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(id) + "/submit", new { version = app.Application.Version }, s.Owner);
        var rejected = await api.PostAsync<MembershipApplicationView>(s.Review(id) + "/reject", new { version = app.Application.Version, reason = "Association membership criteria" }, s.Admin);
        Assert.Equal(MembershipApplicationStatus.REJECTED, rejected.Application.Status);
        Assert.Equal(CompanyStatus.ACTIVE, rejected.Company.Status);
        Assert.Equal(BusinessRegistrationStatus.APPROVED, rejected.ApprovedBusinessRegistration!.Status);
        await using var db = database.OpenContext(); Assert.Empty(await db.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Authorization_Idor_MassAssignment_AndIamDependencyRemainFailClosed()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var app = await s.CreateAsync(api); var id = app.Application.ApplicationId;
        await api.SendAsync(HttpMethod.Get, MembershipScenario.Application(id), null, s.OtherOwner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, s.OtherCatalog + "/membership-applications/" + id, null, s.OtherAdmin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, s.Intake, new { tenantId = s.Tenant, companyId = s.OtherCompany.CompanyId }, s.Owner, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Post, s.Review(id) + "/approve", new { version = app.Application.Version }, s.SuperAdmin, HttpStatusCode.Forbidden);
        Assert.Null((await api.GetAsync<MembershipApplicationView>(s.Review(id), s.Admin)).ApprovedBusinessRegistration);
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task NonActiveCompanies_AndTargetValidationPortErrors_BlockNewAndSubmittedApplications()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        await using (var edit = database.OpenContext()) { (await edit.BusinessRegistrations.SingleAsync(x => x.CompanyId == s.Company.CompanyId)).Status = BusinessRegistrationStatus.REJECTED; await edit.SaveChangesAsync(); }
        Assert.Contains("BUSINESS_REGISTRATION_NOT_APPROVED", await api.SendAsync(HttpMethod.Post, s.Intake, new { tenantId = s.Tenant }, s.Owner, HttpStatusCode.Conflict));
        await using (var edit = database.OpenContext()) { (await edit.BusinessRegistrations.SingleAsync(x => x.CompanyId == s.Company.CompanyId)).Status = BusinessRegistrationStatus.APPROVED; (await edit.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId)).Status = CompanyStatus.SUSPENDED; await edit.SaveChangesAsync(); }
        Assert.Contains("COMPANY_NOT_ACTIVE", await api.SendAsync(HttpMethod.Post, s.Intake, new { tenantId = s.Tenant }, s.Owner, HttpStatusCode.Conflict));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task TransactionsRollBackJoinCreationAndSubmissionAfterSqlFailure()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        using var source = database.OpenContext();
        var options = new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(source.Database.GetConnectionString()).AddInterceptors(new FailAfterSave()).Options;
        await using (var db = new CompanyMembershipDbContext(options)) {
            var service = new MembershipApplicationService(new CompanyStore(db), new ControlledActor(s.ApplicantId), TimeProvider.System, new ControlledTarget(), TestDocuments.Shared);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(s.Company.CompanyId, new() { TenantId = s.Tenant }, default));
        }
        await using (var verify = database.OpenContext()) Assert.Empty(await verify.MembershipApplications.ToArrayAsync());
        var app = await s.CreateAsync(api);
        await using (var db = new CompanyMembershipDbContext(options)) {
            var service = new MembershipApplicationService(new CompanyStore(db), new ControlledActor(s.ApplicantId), TimeProvider.System, new ControlledTarget(), TestDocuments.Shared);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SubmitAsync(app.Application.ApplicationId, new() { Version = app.Application.Version }, default));
        }
        await using var final = database.OpenContext(); Assert.Equal(MembershipApplicationStatus.DRAFT, (await final.MembershipApplications.SingleAsync()).Status); Assert.Empty(await final.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task CompetingReviewCommands_CommitExactlyOneRound_AndMapConflict()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var app = await s.CreateAsync(api); var id = app.Application.ApplicationId;
        app = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(id) + "/submit", new { version = app.Application.Version }, s.Owner);
        async Task<HttpStatusCode> Send() {
            using var request = new HttpRequestMessage(HttpMethod.Post, s.Review(id) + "/reject") { Content = JsonContent.Create(new { version = app.Application.Version, reason = "Rejected membership request" }) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", s.Admin); using var response = await api.Client.SendAsync(request); return response.StatusCode;
        }
        var results = await Task.WhenAll(Send(), Send()); Assert.Equal(1, results.Count(x => x == HttpStatusCode.OK)); Assert.Equal(1, results.Count(x => x == HttpStatusCode.Conflict));
        await using var db = database.OpenContext(); Assert.Equal(MembershipApplicationStatus.REJECTED, (await db.MembershipApplications.SingleAsync()).Status); Assert.Empty(await db.Memberships.ToArrayAsync());
    }

    private sealed class ControlledTarget : ITargetTenantValidation
    {
        public TargetTenantState State { get; set; } = TargetTenantState.ACTIVE;
        public bool Unavailable { get; set; }
        public Task<TargetTenantState> ValidateAsync(Guid id, CancellationToken ct) => Unavailable
            ? throw new BusinessException(503, "TENANT_DEPENDENCY_UNAVAILABLE") : Task.FromResult(State);
    }
    private sealed class ControlledActor(Guid id) : IBusinessActor
    {
        public Guid AccountId => id;
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid companyId, CancellationToken ct) => Task.CompletedTask;
        public Task AssociationAsync(Guid tenantId, CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class FailAfterSave : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Controlled failure after SQL writes before commit.");
    }
}
