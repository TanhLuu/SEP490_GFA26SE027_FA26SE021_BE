using System.Net;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;
namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class RegistrationWorkflowTests(PostgreSqlFixture fixture)
{
    private static RegistrationInput Input(string tax) => new() { Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1), Description = "Business introduction", TaxId = tax, LegalName = "Verified legal name", DisplayName = "Draft company" };
    private static string ApplicantPath(Guid id) => "/api/business-registrations/" + id;
    private static string AdminPath(Guid id) => "/api/admin/business-registrations/" + id;
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task MoreInfoCycle_Approval_IsAtomic_OutboxIsMinimal_AndNoMembershipIsCreated()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var api = new BusinessApi(database);
        var account = Guid.NewGuid(); var reviewer = Guid.NewGuid();
        var applicant = api.Iam.Add(account); var admin = api.Iam.Add(reviewer, role: "SUPER_ADMIN");
        var foreign = api.Iam.Add(Guid.NewGuid());
        var created = await api.PostAsync<RegistrationView>("/api/business-registrations", Input("0123456781"), applicant, HttpStatusCode.Created);
        var id = created.Registration.RegistrationId; var path = ApplicantPath(id);
        Assert.Equal(account, created.Registration.ApplicantAccountId);
        Assert.Equal(BusinessRegistrationStatus.DRAFT, created.Registration.Status);
        Assert.Equal(CompanyStatus.PENDING_VERIFICATION, created.Company.Status);
        Assert.Null(created.Company.VerifiedAt);
        await api.SendAsync(HttpMethod.Get, path, null, foreign, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Put, path, Input("0123456785"), foreign, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, AdminPath(id) + "/approve", new { version = 0 }, admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, "/api/business-registrations", Input("0123456781"), applicant, HttpStatusCode.Conflict);
        // A different tax identity does not allow this account to register another company.
        Assert.Contains("REGISTRATION_ALREADY_EXISTS", await api.SendAsync(HttpMethod.Post, "/api/business-registrations", Input("0123456786"), applicant, HttpStatusCode.Conflict));
        var draftEdit = new RegistrationInput { Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1), Description = "Business introduction", TaxId = "0123456781", LegalName = "Correct legal", DisplayName = "Draft edit",
            Version = 0, CompanyVersion = 0 };
        created = JsonSerializer.Deserialize<RegistrationView>(await api.SendAsync(HttpMethod.Put, path, draftEdit, applicant, HttpStatusCode.OK), BusinessApi.Json)!;
        Assert.Equal(1, created.Registration.Version); Assert.Equal(1, created.Company.Version);
        var document = new { version = 1, documentType = "BUSINESS_REGISTRATION_CERTIFICATE", fileName = "proof.pdf", objectKey = "proof/key",
            contentType = "application/pdf", checksumSha256 = new string('a', 64) };
        await api.SendDocumentAsync(HttpMethod.Post, path + "/documents", document, applicant, HttpStatusCode.Created);
        var view = await api.GetAsync<RegistrationView>(path, applicant);
        view = await api.PostAsync<RegistrationView>(path + "/submit", new { version = view.Registration.Version }, applicant);
        var initialSubmitted = (await api.GetAsync<RegistrationView>(path, applicant)).Registration.SubmittedAt;
        Assert.NotNull(initialSubmitted);
        await api.SendAsync(HttpMethod.Put, path, new RegistrationInput { Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1), Description = "Business introduction", TaxId = "0123456781", LegalName = "Forbidden edit", DisplayName = "Valid name",
            Version = view.Registration.Version, CompanyVersion = view.Company.Version }, applicant, HttpStatusCode.Conflict);
        await api.SendDocumentAsync(HttpMethod.Post, path + "/documents", new { version = view.Registration.Version,
            documentType = "BUSINESS_REGISTRATION_CERTIFICATE", fileName = "x", objectKey = "x", contentType = "x", checksumSha256 = new string('a', 64) }, applicant, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, AdminPath(id) + "/approve", new { version = view.Registration.Version }, admin, HttpStatusCode.Conflict);
        view = await api.PostAsync<RegistrationView>(AdminPath(id) + "/start-review", new { version = view.Registration.Version }, admin);
        Assert.Equal(reviewer, view.Registration.ReviewedByAccountId); Assert.Null(view.Registration.DecisionReason);
        await api.SendAsync(HttpMethod.Post, AdminPath(id) + "/request-more-info", new { version = view.Registration.Version, reason = " " }, admin, HttpStatusCode.BadRequest);
        view = await api.PostAsync<RegistrationView>(AdminPath(id) + "/request-more-info", new { version = view.Registration.Version, reason = "Correct evidence" }, admin);
        await api.SendAsync(HttpMethod.Post, AdminPath(id) + "/approve", new { version = view.Registration.Version }, admin, HttpStatusCode.Conflict);
        view = JsonSerializer.Deserialize<RegistrationView>(await api.SendAsync(HttpMethod.Put, path, new RegistrationInput { Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1), Description = "Business introduction", TaxId = "0123456781",
            LegalName = "Corrected legal", DisplayName = "Corrected profile",
            Version = view.Registration.Version, CompanyVersion = view.Company.Version }, applicant, HttpStatusCode.OK), BusinessApi.Json)!;
        await api.SendDocumentAsync(HttpMethod.Post, path + "/documents", new { version = view.Registration.Version, documentType = "CORRECTION",
            fileName = "new.pdf", objectKey = "proof/new", contentType = "application/pdf", checksumSha256 = new string('b', 64) }, applicant, HttpStatusCode.Created);
        view = await api.GetAsync<RegistrationView>(path, applicant);
        view = await api.PostAsync<RegistrationView>(path + "/resubmit", new { version = view.Registration.Version }, applicant);
        Assert.Equal(initialSubmitted, view.Registration.SubmittedAt);
        view = await api.PostAsync<RegistrationView>(AdminPath(id) + "/start-review", new { version = view.Registration.Version }, admin);
        view = await api.PostAsync<RegistrationView>(AdminPath(id) + "/approve", new { version = view.Registration.Version }, admin);
        Assert.Equal(BusinessRegistrationStatus.APPROVED, view.Registration.Status);
        Assert.Equal(CompanyStatus.ACTIVE, view.Company.Status); Assert.NotNull(view.Company.VerifiedAt);
        Assert.Equal(reviewer, view.Registration.ReviewedByAccountId); Assert.NotNull(view.Registration.ReviewedAt);
        await api.SendAsync(HttpMethod.Post, AdminPath(id) + "/approve", new { version = view.Registration.Version }, admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, path + "/submit", new { version = view.Registration.Version }, applicant, HttpStatusCode.Conflict);
        var histories = await api.GetAsync<BusinessRegistrationHistory[]>(path + "/history", applicant);
        Assert.Equal(6, histories.Length);
        Assert.Contains(histories, h => h.ToStatus == BusinessRegistrationStatus.NEED_MORE_INFO && h.Reason == "Correct evidence");
        Assert.All(histories, h => Assert.NotNull(h.ChangedByAccountId));
        Assert.Equal(2, (await api.GetAsync<BusinessRegistrationDocument[]>(AdminPath(id) + "/documents", admin)).Length);
        await using var db = database.OpenContext();
        var evt = Assert.Single(await db.OutboxMessages.ToArrayAsync());
        Assert.Equal("BusinessRegistrationApproved", evt.EventType); Assert.Equal(OutboxStatus.PENDING, evt.Status);
        using var payload = JsonDocument.Parse(evt.Payload);
        Assert.Equal(5, payload.RootElement.EnumerateObject().Count());
        Assert.Equal(view.Company.Version, payload.RootElement.GetProperty("lifecycleVersion").GetInt64());
        Assert.Equal(id, payload.RootElement.GetProperty("registrationId").GetGuid());
        Assert.Equal(account, payload.RootElement.GetProperty("applicantAccountId").GetGuid());
        Assert.Equal(view.Company.CompanyId, payload.RootElement.GetProperty("companyId").GetGuid());
        Assert.True(payload.RootElement.GetProperty("approvedAt").TryGetDateTimeOffset(out _));
        Assert.Equal(0, await db.Memberships.CountAsync());
        Assert.Equal(1, await db.Companies.CountAsync());
        var listing = await api.GetAsync<RegistrationPage>("/api/admin/business-registrations?status=APPROVED&search=0123456781&page=1&pageSize=20", admin);
        Assert.Single(listing.Items);
        await api.SendAsync(HttpMethod.Get, "/api/admin/business-registrations?pageSize=101", null, admin, HttpStatusCode.BadRequest);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Supplement_RequiresReason_PreservesPendingCompany_AndEvidence()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var api = new BusinessApi(database);
        var applicant = api.Iam.Add(Guid.NewGuid()); var admin = api.Iam.Add(Guid.NewGuid(), role: "SUPER_ADMIN");
        var view = await api.PostAsync<RegistrationView>("/api/business-registrations", Input("0123456782"), applicant, HttpStatusCode.Created);
        var path = ApplicantPath(view.Registration.RegistrationId); var adminPath = AdminPath(view.Registration.RegistrationId);
        await api.SendAsync(HttpMethod.Post, adminPath + "/request-more-info", new { version = 0, reason = "Reason" }, admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Put, path, new RegistrationInput { Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1), Description = "Business introduction", TaxId = "0123456782", LegalName = "Legal", DisplayName = "Valid name",
            Version = 99, CompanyVersion = 0 }, applicant, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, "/api/business-registrations", new { taxId = "spoof", legalName = "x", displayName = "x",
            applicantAccountId = Guid.NewGuid(), status = "APPROVED" }, applicant, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Post, "/api/business-registrations", new { taxId = "invalid-length", legalName = new string('s', 256), displayName = "x" }, applicant, HttpStatusCode.BadRequest);
        view = await api.LegalAsync(view, applicant);
        view = await api.PostAsync<RegistrationView>(path + "/submit", new { version = view.Registration.Version }, applicant);
        await api.SendAsync(HttpMethod.Post, adminPath + "/request-more-info", new { version = view.Registration.Version, reason = "Reason" }, admin, HttpStatusCode.Conflict);
        view = await api.PostAsync<RegistrationView>(adminPath + "/start-review", new { version = view.Registration.Version }, admin);
        await api.SendAsync(HttpMethod.Post, adminPath + "/request-more-info", new { version = view.Registration.Version }, admin, HttpStatusCode.BadRequest);
        view = await api.PostAsync<RegistrationView>(adminPath + "/request-more-info", new { version = view.Registration.Version, reason = "Invalid evidence" }, admin);
        Assert.Equal(BusinessRegistrationStatus.NEED_MORE_INFO, view.Registration.Status);
        Assert.Equal("Invalid evidence", view.Registration.DecisionReason);
        Assert.Equal(CompanyStatus.PENDING_VERIFICATION, view.Company.Status); Assert.Null(view.Company.VerifiedAt);
        await api.SendAsync(HttpMethod.Post, adminPath + "/start-review", new { version = view.Registration.Version }, admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Delete, path + "/documents/" + Guid.NewGuid(), new { version = view.Registration.Version }, applicant, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, adminPath + "/reject", new { version = view.Registration.Version, reason = "unused" }, admin, HttpStatusCode.NotFound);
        await using var db = database.OpenContext();
        Assert.Empty(await db.OutboxMessages.ToArrayAsync()); Assert.Empty(await db.Memberships.ToArrayAsync());
        Assert.Equal(3, await db.BusinessRegistrationHistories.CountAsync());
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ApprovalFailureAfterSqlSave_RollsBackCompanyRegistrationHistoryAndOutbox()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var id = Guid.NewGuid(); var companyId = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        await using (var setup = database.OpenContext())
        {
            setup.Add(new Company { Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1), Description = "Business introduction", CompanyId = companyId, TaxId = "0123456783", LegalName = "Legal", DisplayName = "Display",
                Status = CompanyStatus.PENDING_VERIFICATION, CreatedAt = now, UpdatedAt = now });
            setup.Add(new BusinessRegistration { RegistrationId = id, CompanyId = companyId, ApplicantAccountId = Guid.NewGuid(),
                Status = BusinessRegistrationStatus.UNDER_REVIEW, CreatedAt = now, UpdatedAt = now });
            setup.Add(await TestDocuments.LegalAsync(id));
            await setup.SaveChangesAsync();
        }
        using var source = database.OpenContext();
        var options = new DbContextOptionsBuilder<BizConnect.CompanyMembership.Infrastructure.Persistence.CompanyMembershipDbContext>()
            .UseNpgsql(source.Database.GetConnectionString()).AddInterceptors(new FailAfterSave()).Options;
        await using (var db = new BizConnect.CompanyMembership.Infrastructure.Persistence.CompanyMembershipDbContext(options))
        {
            var service = new RegistrationService(new CompanyStore(db), new AdminActor(), TimeProvider.System, TestDocuments.Shared);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.TransitionAsync(id, BusinessRegistrationStatus.APPROVED, new ReviewCommand { Version = 0 }, true, false, default));
        }
        await using var verify = database.OpenContext();
        Assert.Equal(CompanyStatus.PENDING_VERIFICATION, (await verify.Companies.SingleAsync()).Status);
        Assert.Null((await verify.Companies.SingleAsync()).VerifiedAt);
        Assert.Equal(BusinessRegistrationStatus.UNDER_REVIEW, (await verify.BusinessRegistrations.SingleAsync()).Status);
        Assert.Empty(await verify.BusinessRegistrationHistories.ToArrayAsync());
        Assert.Empty(await verify.OutboxMessages.ToArrayAsync()); Assert.Empty(await verify.Memberships.ToArrayAsync());
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task CompetingApprovals_OnlyOneCommits_AndDuplicateEventCannotEscapeConcurrency()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var companyId = Guid.NewGuid(); var registrationId = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        await using (var db = database.OpenContext())
        {
            db.Add(new Company { Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1), Description = "Business introduction", CompanyId = companyId, TaxId = "0123456784", LegalName = "Legal", DisplayName = "Race",
                Status = CompanyStatus.PENDING_VERIFICATION, CreatedAt = now, UpdatedAt = now });
            db.Add(new BusinessRegistration { RegistrationId = registrationId, CompanyId = companyId, ApplicantAccountId = Guid.NewGuid(),
                Status = BusinessRegistrationStatus.UNDER_REVIEW, CreatedAt = now, UpdatedAt = now });
            db.Add(await TestDocuments.LegalAsync(registrationId));
            await db.SaveChangesAsync();
        }
        await using var api = new BusinessApi(database);
        var admin = api.Iam.Add(Guid.NewGuid(), role: "SUPER_ADMIN");
        async Task<HttpStatusCode> Approve()
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, AdminPath(registrationId) + "/approve")
            { Content = System.Net.Http.Json.JsonContent.Create(new { version = 0 }) };
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", admin);
            using var response = await api.Client.SendAsync(request);
            return response.StatusCode;
        }
        var results = await Task.WhenAll(Approve(), Approve());
        Assert.True(results.Count(x => x == HttpStatusCode.OK) == 1, string.Join(",", results));
        Assert.True(results.Count(x => x == HttpStatusCode.Conflict) == 1, string.Join(",", results));
        await using var verify = database.OpenContext();
        Assert.Single(await verify.OutboxMessages.ToArrayAsync());
        Assert.Single(await verify.BusinessRegistrationHistories.ToArrayAsync());
        Assert.Equal(BusinessRegistrationStatus.APPROVED, (await verify.BusinessRegistrations.SingleAsync()).Status);
        Assert.Equal(CompanyStatus.ACTIVE, (await verify.Companies.SingleAsync()).Status);
        Assert.Empty(await verify.Memberships.ToArrayAsync());
    }
    private sealed class FailAfterSave : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Controlled failure after database writes, before commit.");
    }
    private sealed class AdminActor : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task ApplicantAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task OwnerAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task AssociationAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    }
}
