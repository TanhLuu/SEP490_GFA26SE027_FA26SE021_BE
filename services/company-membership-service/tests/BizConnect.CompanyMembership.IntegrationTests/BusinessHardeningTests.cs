using System.Net;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BizConnect.CompanyMembership.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class BusinessHardeningTests(PostgreSqlFixture fixture)
{
    private sealed class FailedDelivery : IMembershipInvitationDelivery
    { public Task DeliverAsync(Guid id, CancellationToken ct) => throw new BusinessException(503, "CONTROLLED_NOTIFICATION_FAILURE"); }
    [Fact]
    public async Task Legal_binary_evidence_is_authorized_revalidated_at_submit_and_approval_and_download_scoped()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(database);
        var owner = api.Iam.Add(Guid.NewGuid()); var other = api.Iam.Add(Guid.NewGuid()); var sa = api.Iam.Add(Guid.NewGuid(),role:"SUPER_ADMIN");
        var view = await api.PostAsync<RegistrationView>("/api/business-registrations",new RegistrationInput {Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1), Description = "Business introduction", TaxId="1234567890",DisplayName="Company",LegalName="Legal Company"},owner,HttpStatusCode.Created);
        var id=view.Registration.RegistrationId; var path=$"/api/business-registrations/{id}"; var admin=$"/api/admin/business-registrations/{id}";
        Assert.Contains("REGISTRATION_DOCUMENTS_REQUIRED",await api.SendAsync(HttpMethod.Post,path+"/submit",new {version=0},owner,HttpStatusCode.BadRequest));
        await api.SendDocumentAsync(HttpMethod.Post,path+"/documents",new {version=0,documentType="BUSINESS_REGISTRATION_CERTIFICATE",fileName="legal.pdf"},other,HttpStatusCode.Forbidden);
        view=await api.LegalAsync(view,owner); var document=Assert.Single(await api.GetAsync<BizConnect.CompanyMembership.Domain.Entities.BusinessRegistrationDocument[]>(path+"/documents",owner));
        await api.SendAsync(HttpMethod.Get,path+$"/documents/{document.DocumentId}/download",null,other,HttpStatusCode.Forbidden);
        Assert.StartsWith("%PDF-",await api.SendAsync(HttpMethod.Get,path+$"/documents/{document.DocumentId}/download",null,owner,HttpStatusCode.OK));
        // SA previews evidence inline (/view); the binary download route is owner-only.
        Assert.StartsWith("%PDF-",await api.SendAsync(HttpMethod.Get,admin+$"/documents/{document.DocumentId}/view",null,sa,HttpStatusCode.OK));
        view=await api.PostAsync<RegistrationView>(path+"/submit",new {version=view.Registration.Version},owner);
        view=await api.PostAsync<RegistrationView>(admin+"/start-review",new {version=view.Registration.Version},sa);
        // The API view never exposes storage keys; the test removes the stored binary by the key held in the database.
        string objectKey; await using(var keys=database.OpenContext()) objectKey=(await keys.Set<BizConnect.CompanyMembership.Domain.Entities.BusinessRegistrationDocument>().SingleAsync(x=>x.DocumentId==document.DocumentId)).ObjectKey;
        await TestDocuments.Shared.DeleteAsync("registration",id,objectKey,default);
        Assert.Contains("DOCUMENT_BINARY_MISSING",await api.SendAsync(HttpMethod.Post,admin+"/approve",new {version=view.Registration.Version},sa,HttpStatusCode.Conflict));
        await using var verify=database.OpenContext(); Assert.Equal(CompanyStatus.PENDING_VERIFICATION,(await verify.Companies.SingleAsync()).Status);
    }
    [Fact]
    public async Task Owner_email_lookup_requires_live_eligibility_and_invitation_replay_survives_delivery_failure()
    {
        await using var database=await fixture.CreateDatabaseAsync(); await using var api=new BusinessApi(database,invitationDelivery:new FailedDelivery());
        var s=new MembershipScenario(); await s.SeedAsync(database,api);
        await using(var db=database.OpenContext()) { var c=await db.Companies.SingleAsync(x=>x.CompanyId==s.Company.CompanyId); c.TaxId="tax-only-search-991199"; c.DisplayName="Lookup target company"; await db.SaveChangesAsync(); }
        // Both scenario companies have live owners; a distinct name makes the name search target exactly one.
        var lookup=s.Catalog+"/company-lookup?search="; var email=$"owner-{s.ApplicantId:N}@example.test";
        Assert.Equal(s.Company.CompanyId,Assert.Single((await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup+email,s.Admin)).Items).CompanyId);
        Assert.Equal(s.Company.CompanyId,Assert.Single((await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup+Uri.EscapeDataString("Lookup target company"),s.Admin)).Items).CompanyId);
        Assert.Empty((await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup+"tax-only-search-991199",s.Admin)).Items);
        var requestId=Guid.NewGuid(); var path=s.Catalog+"/membership-invitations"; var input=new {companyId=s.Company.CompanyId,clientRequestId=requestId};
        var first=await api.PostAsync<MembershipInvitationView>(path,input,s.Admin,HttpStatusCode.Created);
        var replay=await api.PostAsync<MembershipInvitationView>(path,input,s.Admin,HttpStatusCode.Created); Assert.Equal(first.Invitation.InvitationId,replay.Invitation.InvitationId);
        await using(var db=database.OpenContext()) { Assert.Single(await db.MembershipInvitations.ToArrayAsync()); Assert.Single(await db.OutboxMessages.Where(x=>x.EventType==MembershipInvitationDelivery.EventType).ToArrayAsync()); Assert.Empty(await db.Memberships.ToArrayAsync()); }
        await api.SendAsync(HttpMethod.Post,path,new {companyId=s.OtherCompany.CompanyId,clientRequestId=requestId},s.Admin,HttpStatusCode.Conflict);
        api.Iam.Identities.TryRemove(s.Owner,out _);
        Assert.Empty((await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup+email,s.Admin)).Items);
    }
}
