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
    public async Task Catalog_IsTenantScoped_Unique_Descriptive_AndDiscoveryUsesOnlyActiveDefinitions()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var tier = await s.TierAsync(api); var foreignTier = await s.TierAsync(api, otherTenant: true);
        var tiers = s.Catalog + "/membership-tiers"; var path = tiers + "/" + tier.TierId;
        await api.SendAsync(HttpMethod.Post, tiers, new { code = tier.Code, name = "Duplicate" }, s.Admin, HttpStatusCode.Conflict);
        var benefit = await api.PostAsync<MembershipTierBenefit>(path + "/benefits", new { benefitName = "Descriptive networking", sortOrder = 2 }, s.Admin, HttpStatusCode.Created);
        await api.SendAsync(HttpMethod.Put, path, new { code = "UPDATED", name = "Updated", description = "Metadata only" }, s.Admin, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Put, path + "/benefits/" + benefit.TierBenefitId, new { benefitName = "Updated benefit", sortOrder = 1 }, s.Admin, HttpStatusCode.OK);
        Assert.Single(await api.GetAsync<MembershipTierBenefit[]>(path + "/benefits", s.Admin));
        await api.SendAsync(HttpMethod.Get, tiers + "/" + foreignTier.TierId, null, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Delete, tiers + "/" + foreignTier.TierId + "/benefits/" + benefit.TierBenefitId, null, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Delete, path, null, s.Admin, HttpStatusCode.MethodNotAllowed);
        var req = await s.RequirementAsync(api, "INFO", "INFORMATION");
        await s.RequirementAsync(api, "INFO", "DOCUMENT", otherTenant: true);
        await api.SendAsync(HttpMethod.Post, s.Catalog + "/membership-requirements", new { code = "INFO", name = "duplicate", requirementType = "DOCUMENT" }, s.Admin, HttpStatusCode.Conflict);
        var reqPath = s.Catalog + "/membership-requirements/" + req.MembershipRequirementId;
        await api.SendAsync(HttpMethod.Put, reqPath, new { version = 0, code = "UPDATED_INFO", name = "Updated information", requirementType = "INFORMATION", isRequired = true, sortOrder = 3 }, s.Admin, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Put, reqPath, new { version = 0, code = "STALE", name = "Stale", requirementType = "DOCUMENT" }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Delete, reqPath, null, s.Admin, HttpStatusCode.MethodNotAllowed);
        var options = await api.GetAsync<MembershipOptions>(s.Options, s.Owner);
        Assert.Single(options.Tiers); Assert.Single(options.Benefits); Assert.Single(options.Requirements);
        Assert.Equal("NOT_YET_INTEGRATED", options.AuthoritativeFeeStatus); Assert.Equal("NOT_VERIFIED", options.TenantValidationStatus);
        await api.PostAsync<MembershipTier>(path + "/deactivate", new { }, s.Admin);
        await api.PostAsync<MembershipRequirement>(reqPath + "/deactivate", new { version = 1 }, s.Admin);
        options = await api.GetAsync<MembershipOptions>(s.Options, s.Owner);
        Assert.Empty(options.Tiers); Assert.Empty(options.Benefits); Assert.Empty(options.Requirements);
        await api.PostAsync<MembershipTier>(path + "/activate", new { }, s.Admin);
        await api.PostAsync<MembershipRequirement>(reqPath + "/activate", new { version = 2 }, s.Admin);
        Assert.Single((await api.GetAsync<MembershipPage<MembershipTier>>(tiers + "?status=ACTIVE&page=1&pageSize=1", s.Admin)).Items);
        Assert.Single((await api.GetAsync<MembershipPage<MembershipRequirement>>(s.Catalog + "/membership-requirements?status=ACTIVE", s.Admin)).Items);
        await api.SendAsync(HttpMethod.Get, tiers + "?pageSize=101", null, s.Admin, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Get, s.Catalog + "/membership-requirements?status=UNKNOWN", null, s.Admin, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Delete, path + "/benefits/" + benefit.TierBenefitId, null, s.Admin, HttpStatusCode.NoContent);
        Assert.Empty(await api.GetAsync<MembershipTierBenefit[]>(path + "/benefits", s.Admin));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task DraftSnapshots_AreImmutable_AndNewDefinitionsAffectOnlyFutureApplications()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api);
        var original = await s.RequirementAsync(api, "ORIGINAL", "INFORMATION");
        var inactive = await s.RequirementAsync(api, "INACTIVE", "DOCUMENT");
        await api.PostAsync<MembershipRequirement>(s.Catalog + "/membership-requirements/" + inactive.MembershipRequirementId + "/deactivate", new { version = 0 }, s.Admin);
        await s.RequirementAsync(api, "FOREIGN", "DOCUMENT", otherTenant: true);
        var first = await s.CreateAsync(api); var snapshot = Assert.Single(first.Requirements);
        Assert.Equal(s.ApplicantId, first.Application.SubmittedByAccountId); Assert.Equal(MembershipApplicationStatus.DRAFT, first.Application.Status);
        Assert.Null(first.Application.SubmittedAt); Assert.Null(first.Application.ApprovedTierId);
        Assert.Null(first.Application.InvitationId);
        var reqPath = s.Catalog + "/membership-requirements/" + original.MembershipRequirementId;
        await api.SendAsync(HttpMethod.Put, reqPath, new { version = 0, code = "CHANGED", name = "Changed", requirementType = "DOCUMENT", isRequired = false }, s.Admin, HttpStatusCode.OK);
        await s.RequirementAsync(api, "NEW", "DOCUMENT");
        var second = await s.CreateAsync(api);
        Assert.Equal(2, second.Requirements.Count);
        Assert.Contains(second.Requirements, x => x.RequirementCodeSnapshot == "CHANGED" && x.RequirementTypeSnapshot == RequirementType.DOCUMENT && !x.IsRequiredSnapshot);
        await api.PostAsync<MembershipRequirement>(reqPath + "/deactivate", new { version = 1 }, s.Admin);
        var third = await s.CreateAsync(api); Assert.Single(third.Requirements);
        var foreign = await s.CreateAsync(api, tenantId: s.OtherTenant); Assert.Equal("FOREIGN", Assert.Single(foreign.Requirements).RequirementCodeSnapshot);
        var historical = Assert.Single((await View(api, s, first.Application.ApplicationId)).Requirements);
        Assert.Equal(snapshot.ApplicationRequirementId, historical.ApplicationRequirementId);
        Assert.Equal("ORIGINAL", historical.RequirementCodeSnapshot); Assert.Equal("ORIGINAL", historical.RequirementNameSnapshot);
        Assert.Equal(RequirementType.INFORMATION, historical.RequirementTypeSnapshot); Assert.True(historical.IsRequiredSnapshot);
        await api.SendAsync(HttpMethod.Put, MembershipScenario.Application(first.Application.ApplicationId) + "/requirements/" + snapshot.ApplicationRequirementId + "/response",
            new { version = 0, responseText = "x", isRequiredSnapshot = false }, s.Owner, HttpStatusCode.BadRequest);
        await using var db = database.OpenContext();
        Assert.Equal(4, await db.MembershipApplications.CountAsync()); Assert.Empty(await db.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Completeness_EnforcesSnapshotInformationAndLinkedDocuments_AndSubmittedEvidenceIsImmutable()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); var tier = await s.TierAsync(api); var foreignTier = await s.TierAsync(api, otherTenant: true);
        await s.RequirementAsync(api, "INFO", "INFORMATION"); await s.RequirementAsync(api, "DOCUMENT", "DOCUMENT");
        await s.RequirementAsync(api, "OPTIONAL", "INFORMATION", false);
        await api.SendAsync(HttpMethod.Post, s.Intake, new { tenantId = s.Tenant, requestedTierId = foreignTier.TierId }, s.Owner, HttpStatusCode.NotFound);
        var app = await s.CreateAsync(api, tier.TierId); var other = await s.CreateAsync(api);
        var id = app.Application.ApplicationId; var path = MembershipScenario.Application(id);
        var info = app.Requirements.Single(x => x.RequirementCodeSnapshot == "INFO");
        var doc = app.Requirements.Single(x => x.RequirementCodeSnapshot == "DOCUMENT");
        await api.SendAsync(HttpMethod.Post, path + "/submit", new { version = 0 }, s.Owner, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Put, path + "/requirements/" + info.ApplicationRequirementId + "/response", new { version = 0, responseText = " " }, s.Owner, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Post, path + "/submit", new { version = 1 }, s.Owner, HttpStatusCode.Conflict);
        var answer = JsonSerializer.Deserialize<MembershipApplicationRequirement>(await api.SendAsync(HttpMethod.Put, path + "/requirements/" + info.ApplicationRequirementId + "/response",
            new { version = 1, responseText = "Meaningful information" }, s.Owner, HttpStatusCode.OK), BusinessApi.Json)!;
        Assert.NotNull(answer.CompletedAt);
        await api.SendAsync(HttpMethod.Put, path + "/requirements/" + doc.ApplicationRequirementId + "/response", new { version = 2, responseText = "not a document" }, s.Owner, HttpStatusCode.BadRequest);
        await api.SendDocumentAsync(HttpMethod.Post, path + "/documents", Document(2, info.ApplicationRequirementId), s.Owner, HttpStatusCode.BadRequest);
        await api.SendDocumentAsync(HttpMethod.Post, path + "/documents", Document(2, other.Requirements.Single(x => x.RequirementTypeSnapshot == RequirementType.DOCUMENT).ApplicationRequirementId), s.Owner, HttpStatusCode.NotFound);
        var extra = await api.PostDocumentAsync<MembershipApplicationDocument>(path + "/documents", Document(2), s.Owner, HttpStatusCode.Created);
        await api.SendAsync(HttpMethod.Post, path + "/submit", new { version = 3 }, s.Owner, HttpStatusCode.Conflict);
        await api.SendDocumentAsync(HttpMethod.Put, path + "/documents/" + extra.DocumentId, Document(3, doc.ApplicationRequirementId), s.Owner, HttpStatusCode.OK);
        await api.PostAsync<MembershipTier>(s.Catalog + "/membership-tiers/" + tier.TierId + "/deactivate", new { }, s.Admin);
        await api.SendAsync(HttpMethod.Post, path + "/submit", new { version = 4 }, s.Owner, HttpStatusCode.Conflict);
        Assert.Equal(tier.TierId, (await View(api, s, id)).Application.RequestedTierId);
        await api.SendAsync(HttpMethod.Put, path, new { version = 4, requestedTierId = (Guid?)null }, s.Owner, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Put, path, new { version = 4 }, s.Owner, HttpStatusCode.Conflict);
        app = await api.PostAsync<MembershipApplicationView>(path + "/submit", new { version = 5 }, s.Owner);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, app.Application.Status); Assert.NotNull(app.Application.SubmittedAt);
        var v = app.Application.Version;
        await api.SendAsync(HttpMethod.Put, path, new { version = v }, s.Owner, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Put, path + "/requirements/" + info.ApplicationRequirementId + "/response", new { version = v, responseText = "mutation" }, s.Owner, HttpStatusCode.Conflict);
        await api.SendDocumentAsync(HttpMethod.Post, path + "/documents", Document(v), s.Owner, HttpStatusCode.Conflict);
        await api.SendDocumentAsync(HttpMethod.Put, path + "/documents/" + extra.DocumentId, Document(v), s.Owner, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Delete, path + "/documents/" + extra.DocumentId, null, s.Owner, HttpStatusCode.MethodNotAllowed);
        Assert.Equal(3, (await api.GetAsync<MembershipApplicationRequirement[]>(path + "/requirements", s.Owner)).Length);
        Assert.Single(await api.GetAsync<MembershipApplicationDocument[]>(path + "/documents", s.Owner));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task MoreInfo_MultipleRounds_RequireResponsesAndCompleteness_ThenRejectWithoutMembershipOrCompanyChanges()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); await s.RequirementAsync(api, "INFO", "INFORMATION");
        var app = await s.CreateAsync(api); var id = app.Application.ApplicationId; var path = MembershipScenario.Application(id);
        var req = Assert.Single(app.Requirements);
        await api.SendAsync(HttpMethod.Post, s.Review(id) + "/reject", new { version = 0, reason = "early" }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Put, path + "/requirements/" + req.ApplicationRequirementId + "/response", new { version = 0, responseText = "Original" }, s.Owner, HttpStatusCode.OK);
        await api.PostAsync<MembershipApplicationView>(path + "/submit", new { version = 1 }, s.Owner);
        var initial = (await View(api, s, id)).Application.SubmittedAt;
        for (var round = 0; round < 2; round++)
        {
            var version = await s.VersionAsync(api, id);
            await api.SendAsync(HttpMethod.Post, s.Review(id) + "/request-more-info", new { version, message = " " }, s.Admin, HttpStatusCode.BadRequest);
            var request = await api.PostAsync<MembershipInformationRequest>(s.Review(id) + "/request-more-info", new { version, message = "Round " + round }, s.Admin);
            Assert.Equal(s.ReviewerId, request.RequestedByAccountId); Assert.Equal(InformationRequestStatus.OPEN, request.Status);
            var v = await s.VersionAsync(api, id);
            await api.SendAsync(HttpMethod.Post, path + "/resubmit", new { version = v }, s.Owner, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Post, path + "/information-requests/" + request.InformationRequestId + "/respond", new { version = v, responseMessage = " " }, s.Owner, HttpStatusCode.BadRequest);
            var responded = await api.PostAsync<MembershipInformationRequest>(path + "/information-requests/" + request.InformationRequestId + "/respond", new { version = v, responseMessage = "Corrected" }, s.Owner);
            Assert.Equal(InformationRequestStatus.RESPONDED, responded.Status); Assert.NotNull(responded.RespondedAt);
            v = await s.VersionAsync(api, id);
            await api.SendAsync(HttpMethod.Post, path + "/information-requests/" + request.InformationRequestId + "/respond", new { version = v, responseMessage = "again" }, s.Owner, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Put, path + "/requirements/" + req.ApplicationRequirementId + "/response", new { version = v, responseText = "" }, s.Owner, HttpStatusCode.OK);
            v = await s.VersionAsync(api, id);
            await api.SendAsync(HttpMethod.Post, path + "/resubmit", new { version = v }, s.Owner, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Put, path + "/requirements/" + req.ApplicationRequirementId + "/response", new { version = v, responseText = "Round correction" }, s.Owner, HttpStatusCode.OK);
            v = await s.VersionAsync(api, id);
            await api.PostDocumentAsync<MembershipApplicationDocument>(path + "/documents", Document(v), s.Owner, HttpStatusCode.Created);
            app = await api.PostAsync<MembershipApplicationView>(path + "/resubmit", new { version = await s.VersionAsync(api, id) }, s.Owner);
            Assert.Equal(MembershipApplicationStatus.SUBMITTED, app.Application.Status);
            Assert.All(app.InformationRequests, x => Assert.Equal(InformationRequestStatus.CLOSED, x.Status));
            Assert.Equal(round + 1, app.InformationRequests.Count);
        }
        Assert.True((await View(api, s, id)).Application.SubmittedAt > initial);
        var reviewed = await api.GetAsync<MembershipApplicationView>(s.Review(id), s.Admin);
        Assert.Equal(s.Company.CompanyId, reviewed.Company.CompanyId);
        var listing = await api.GetAsync<MembershipPage<MembershipApplication>>(s.Catalog + "/membership-applications?status=SUBMITTED&companyId=" + s.Company.CompanyId + "&search=membership-a&pageSize=1", s.Admin);
        Assert.Single(listing.Items);
        await api.SendAsync(HttpMethod.Get, s.Catalog + "/membership-applications?pageSize=101", null, s.Admin, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Post, s.Review(id) + "/reject", new { version = app.Application.Version, reason = " " }, s.Admin, HttpStatusCode.BadRequest);
        app = await api.PostAsync<MembershipApplicationView>(s.Review(id) + "/reject", new { version = app.Application.Version, reason = "Evidence rejected" }, s.Admin);
        Assert.Equal(MembershipApplicationStatus.REJECTED, app.Application.Status); Assert.Equal(s.ReviewerId, app.Application.ReviewedByAccountId);
        Assert.NotNull(app.Application.ReviewedAt); Assert.Equal("Evidence rejected", app.Application.DecisionReason);
        await api.SendAsync(HttpMethod.Post, path + "/resubmit", new { version = app.Application.Version }, s.Owner, HttpStatusCode.Conflict);
        await using var db = database.OpenContext();
        Assert.Equal(CompanyStatus.ACTIVE, (await db.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId)).Status);
        Assert.Empty(await db.Memberships.ToArrayAsync()); Assert.Empty(await db.OutboxMessages.ToArrayAsync());
        Assert.Equal(2, await db.MembershipInformationRequests.CountAsync()); Assert.Equal(2, await db.MembershipApplicationDocuments.CountAsync());
        Assert.DoesNotContain(typeof(ReviewCompany).GetProperties(), x => x.Name.Contains("Contact") || x.Name.Contains("Representative") || x.Name.Contains("B2B"));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Authorization_Idor_MassAssignment_AndIamDependencyRemainFailClosed()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); var tier = await s.TierAsync(api); var req = await s.RequirementAsync(api, "INFO", "INFORMATION", false);
        var app = await s.CreateAsync(api); var foreign = await s.CreateAsync(api, tenantId: s.OtherTenant);
        var id = app.Application.ApplicationId; var path = MembershipScenario.Application(id);
        foreach (var token in new[] { s.SuperAdmin, s.Owner, s.Custom, s.UnitStaff })
        {
            await api.SendAsync(HttpMethod.Get, s.Catalog + "/membership-tiers", null, token, HttpStatusCode.Forbidden);
            await api.SendAsync(HttpMethod.Post, s.Catalog + "/membership-requirements", new { code = "DENIED", name = "x", requirementType = "INFORMATION" }, token, HttpStatusCode.Forbidden);
            await api.SendAsync(HttpMethod.Get, s.Review(id), null, token, HttpStatusCode.Forbidden);
            await api.SendAsync(HttpMethod.Post, s.Review(id) + "/reject", new { version = 0, reason = "x" }, token, HttpStatusCode.Forbidden);
        }
        await api.SendAsync(HttpMethod.Get, path, null, null, HttpStatusCode.Unauthorized);
        await api.SendAsync(HttpMethod.Get, path, null, s.OtherOwner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, s.Intake, new { tenantId = s.Tenant }, s.OtherOwner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, s.Options, null, s.OtherOwner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, s.OtherCatalog + "/membership-tiers", null, s.Admin, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, s.Review(foreign.Application.ApplicationId), null, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Get, s.OtherCatalog + "/membership-requirements/" + req.MembershipRequirementId, null, s.OtherAdmin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, "/api/companies/" + s.Company.CompanyId, new { version = 0, displayName = "tamper" }, s.Admin, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, s.Intake, new { tenantId = s.Tenant, status = "APPROVED", submittedByAccountId = Guid.NewGuid() }, s.Owner, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Put, path, new { version = 0, approvedTierId = tier.TierId }, s.Owner, HttpStatusCode.BadRequest);
        app = await api.PostAsync<MembershipApplicationView>(path + "/submit", new { version = 0 }, s.Owner);
        var info = await api.PostAsync<MembershipInformationRequest>(s.Review(id) + "/request-more-info", new { version = app.Application.Version, message = "Additional evidence" }, s.Admin);
        var v = await s.VersionAsync(api, id);
        await api.SendAsync(HttpMethod.Post, path + "/information-requests/" + info.InformationRequestId + "/respond", new { version = v, responseMessage = "steal" }, s.OtherOwner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, path + "/information-requests/" + info.InformationRequestId + "/respond", new { version = v, responseMessage = "x", status = "CLOSED" }, s.Owner, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Post, s.Review(id) + "/approve", new { version = v }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, path + "/withdraw", new { version = v }, s.Owner, HttpStatusCode.NotFound);
        api.Iam.Unavailable = true;
        await api.SendAsync(HttpMethod.Get, path, null, s.Owner, HttpStatusCode.ServiceUnavailable);
        await api.SendAsync(HttpMethod.Get, s.Catalog + "/membership-tiers", null, s.Admin, HttpStatusCode.ServiceUnavailable);
        Assert.Contains(api.Iam.Calls, x => x.Contains("scopeType=TENANT"));
        await using var db = database.OpenContext(); Assert.Empty(await db.Memberships.ToArrayAsync());
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task NonActiveCompanies_AndTargetValidationPortErrors_BlockNewAndSubmittedApplications()
    {
        await using var database = await fixture.CreateDatabaseAsync(); var validator = new ControlledTarget();
        await using var api = new BusinessApi(database, validator); var s = await Arrange(database, api);
        // This is an application-port contract test, NOT a fabricated Platform wire integration or live Tenant verification.
        validator.State = TargetTenantState.NOT_FOUND;
        await api.SendAsync(HttpMethod.Post, s.Intake, new { tenantId = s.Tenant }, s.Owner, HttpStatusCode.NotFound);
        validator.State = TargetTenantState.NOT_ACTIVE;
        await api.SendAsync(HttpMethod.Get, s.Options, null, s.Owner, HttpStatusCode.Conflict);
        validator.Unavailable = true;
        await api.SendAsync(HttpMethod.Post, s.Intake, new { tenantId = s.Tenant }, s.Owner, HttpStatusCode.ServiceUnavailable);
        validator.Unavailable = false; validator.State = TargetTenantState.ACTIVE;
        var app = await s.CreateAsync(api); var path = MembershipScenario.Application(app.Application.ApplicationId);
        validator.Unavailable = true;
        await api.SendAsync(HttpMethod.Post, path + "/submit", new { version = 0 }, s.Owner, HttpStatusCode.ServiceUnavailable);
        validator.Unavailable = false;
        foreach (var status in Enum.GetValues<CompanyStatus>().Where(x => x != CompanyStatus.ACTIVE))
        {
            await using (var db = database.OpenContext())
            { var company = await db.Companies.SingleAsync(x => x.CompanyId == s.Company.CompanyId); company.Status = status; await db.SaveChangesAsync(); }
            await api.SendAsync(HttpMethod.Post, s.Intake, new { tenantId = s.Tenant }, s.Owner, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Post, path + "/submit", new { version = 0 }, s.Owner, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Get, s.Options, null, s.Owner, HttpStatusCode.Conflict);
        }
        await using var verify = database.OpenContext();
        Assert.Single(await verify.MembershipApplications.ToArrayAsync());
        Assert.Equal(MembershipApplicationStatus.DRAFT, (await verify.MembershipApplications.SingleAsync()).Status);
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Transactions_RollBackDraftSnapshotsMoreInfoAndResubmit_AfterSqlWasWritten()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); await s.RequirementAsync(api, "OPTIONAL", "INFORMATION", false);
        using var source = database.OpenContext();
        var options = new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(source.Database.GetConnectionString()).AddInterceptors(new FailAfterSave()).Options;
        async Task Fail(Func<MembershipApplicationService, Task> operation)
        {
            await using var db = new CompanyMembershipDbContext(options);
            await Assert.ThrowsAsync<InvalidOperationException>(() => operation(new MembershipApplicationService(new CompanyStore(db), new ControlledActor(s.ApplicantId), TimeProvider.System, new ControlledTarget(), TestDocuments.Shared)));
        }
        await Fail(service => service.CreateAsync(s.Company.CompanyId, new ApplicationCreateInput { TenantId = s.Tenant }, default));
        await using (var verify = database.OpenContext()) { Assert.Empty(await verify.MembershipApplications.ToArrayAsync()); Assert.Empty(await verify.MembershipApplicationRequirements.ToArrayAsync()); }
        var app = await s.CreateAsync(api); var id = app.Application.ApplicationId; var path = MembershipScenario.Application(id);
        app = await api.PostAsync<MembershipApplicationView>(path + "/submit", new { version = 0 }, s.Owner);
        await Fail(service => service.MoreInfoAsync(s.Tenant, id, new MoreInformationInput { Version = app.Application.Version, Message = "Fail atomically" }, default));
        await using (var verify = database.OpenContext()) { Assert.Equal(MembershipApplicationStatus.SUBMITTED, (await verify.MembershipApplications.SingleAsync()).Status); Assert.Empty(await verify.MembershipInformationRequests.ToArrayAsync()); }
        var request = await api.PostAsync<MembershipInformationRequest>(s.Review(id) + "/request-more-info", new { version = app.Application.Version, message = "Real round" }, s.Admin);
        await api.PostAsync<MembershipInformationRequest>(path + "/information-requests/" + request.InformationRequestId + "/respond", new { version = await s.VersionAsync(api, id), responseMessage = "Answer" }, s.Owner);
        var version = await s.VersionAsync(api, id);
        await Fail(service => service.SubmitAsync(id, new VersionCommand { Version = version }, true, default));
        await using (var verify = database.OpenContext())
        {
            Assert.Equal(MembershipApplicationStatus.NEED_MORE_INFO, (await verify.MembershipApplications.SingleAsync()).Status);
            Assert.Equal(InformationRequestStatus.RESPONDED, (await verify.MembershipInformationRequests.SingleAsync()).Status);
            Assert.Empty(await verify.Memberships.ToArrayAsync());
        }
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task CompetingReviewCommands_CommitExactlyOneRound_AndMapConflict()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var s = await Arrange(database, api); var app = await s.CreateAsync(api); var id = app.Application.ApplicationId;
        app = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(id) + "/submit", new { version = 0 }, s.Owner);
        async Task<HttpStatusCode> Send()
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, s.Review(id) + "/request-more-info") { Content = JsonContent.Create(new { version = app.Application.Version, message = "Concurrent review" }) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", s.Admin);
            using var response = await api.Client.SendAsync(request); return response.StatusCode;
        }
        var results = await Task.WhenAll(Send(), Send());
        Assert.Equal(1, results.Count(x => x == HttpStatusCode.OK)); Assert.Equal(1, results.Count(x => x == HttpStatusCode.Conflict));
        await using var verify = database.OpenContext(); Assert.Single(await verify.MembershipInformationRequests.ToArrayAsync());
        Assert.Equal(MembershipApplicationStatus.NEED_MORE_INFO, (await verify.MembershipApplications.SingleAsync()).Status);
        Assert.Empty(await verify.Memberships.ToArrayAsync());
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
