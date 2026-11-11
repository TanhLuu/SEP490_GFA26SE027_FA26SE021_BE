using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.MemberProfiles.Queries;

// FN-030-01 View member list, profile and history
public sealed class MemberViewDocumentTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly FakeDocuments _files=new();
    private MemberProfileActions Actions() => new(_store,_actor,new FakeProjections(_store),_files);
    private async Task<BusinessRegistrationDocument> Evidence(BusinessRegistration registration)
    {
        using var bytes=new MemoryStream(FakeDocuments.Png); var stored=await _files.PutAsync("registration",registration.RegistrationId,bytes,"image/png",default);
        return _store.Seed(new BusinessRegistrationDocument { DocumentId=Guid.NewGuid(),RegistrationId=registration.RegistrationId,DocumentType="ESTABLISHMENT",FileName="decision.png",ObjectKey=stored.ObjectKey,ChecksumSha256=stored.ChecksumSha256,ContentType=stored.ContentType,UploadedAt=TestData.Now });
    }

    [Fact, UnitCase("FN-030-01", "UTCID02", "N", Pre = "Member with an approved registration document", Input = "AA views the document",
        Return = "File bytes read from the member's own dossier", Exception = "None")]
    public async Task FN030_01_UTCID02_ReadsApprovedDocumentInMembersDossier()
    {
        var registration = TestData.ApprovedBusiness(_store);
        var member = TestData.Member(_store);

        var file = await Evidence(registration);
        var result = await new MemberViewDocumentQueryHandler(Actions(), _store, _files).Handle(new(TestData.TenantId, member.MembershipId, file.DocumentId), default);

        Assert.Equal(FakeDocuments.Png, result.Bytes);
        Assert.Equal(("registration", registration.RegistrationId, file.ObjectKey), Assert.Single(_files.Reads));
    }
}
