using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Queries;

// FN-019-01 Create, save and supplement registration applications
public sealed class DownloadRegistrationDocumentTests
{
    private readonly RegistrationWorld _w = new();
    private async Task<BusinessRegistrationDocument> Evidence(BusinessRegistration registration)
    {
        _w.Store.Seed(TestData.DocumentType());
        using var bytes=new MemoryStream(FakeDocuments.Png); var stored=await _w.Files.PutAsync("registration",registration.RegistrationId,bytes,"image/png",default);
        return _w.Store.Seed(new BusinessRegistrationDocument { DocumentId=Guid.NewGuid(),RegistrationId=registration.RegistrationId,DocumentType="ESTABLISHMENT",FileName="decision.png",ObjectKey=stored.ObjectKey,ChecksumSha256=stored.ChecksumSha256,ContentType=stored.ContentType,UploadedAt=TestData.Now });
    }

    private Task<DocumentDownload> Read(BusinessRegistration row, BusinessRegistrationDocument file) =>
        new DownloadRegistrationDocumentQueryHandler(_w.Actions(), _w.Store, _w.Files).Handle(new(row.RegistrationId, file.DocumentId, false), default);

    [Fact, UnitCase("FN-019-01", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN019_01_UTCID05_DownloadsOwnedEvidence()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        var result = await Read(row, file);

        Assert.Equal(FakeDocuments.Png, result.Bytes);
        Assert.Equal("decision.png", result.FileName);
        Assert.Equal(0, _w.Store.Saves);
    }
}
