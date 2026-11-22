using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Queries.DownloadApprovedBusinessDocument;

public sealed class DownloadApprovedBusinessDocumentQueryHandlerTests
{
    private readonly MembershipApplicationWorld _w = new();
    private async Task<BusinessRegistrationDocument> Evidence()
    {
        var registration=_w.Store.Rows<BusinessRegistration>().Single(); using var bytes=new MemoryStream(FakeDocuments.Png); var stored=await _w.Files.PutAsync("registration",registration.RegistrationId,bytes,"image/png",default);
        return _w.Store.Seed(new BusinessRegistrationDocument { DocumentId=Guid.NewGuid(),RegistrationId=registration.RegistrationId,DocumentType="ESTABLISHMENT",FileName="decision.png",ObjectKey=stored.ObjectKey,ContentType=stored.ContentType,ChecksumSha256=stored.ChecksumSha256,UploadedAt=TestData.Now });
    }

    [Fact]
    public async Task AssociationReadsSubmittedBusinessDossier()
    {
        var row = _w.Seed();

        var file = await Evidence();
        var result = await new DownloadApprovedBusinessDocumentQueryHandler(_w.Actions(), _w.Store, _w.Files).Handle(new(row.ApplicationId, file.DocumentId, TestData.TenantId), default);

        Assert.Equal(FakeDocuments.Png, result.Bytes);
        Assert.Single(_w.Files.Reads);
    }
}
