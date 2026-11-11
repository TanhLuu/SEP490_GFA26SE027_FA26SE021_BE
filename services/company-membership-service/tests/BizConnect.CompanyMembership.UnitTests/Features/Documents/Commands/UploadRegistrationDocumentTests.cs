using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands;

// FN-019-01 Create, save and supplement registration applications
public sealed class UploadRegistrationDocumentTests
{
    private readonly RegistrationWorld _w = new();
    private async Task<BusinessRegistrationDocument> Evidence(BusinessRegistration registration)
    {
        _w.Store.Seed(TestData.DocumentType());
        using var bytes=new MemoryStream(FakeDocuments.Png); var stored=await _w.Files.PutAsync("registration",registration.RegistrationId,bytes,"image/png",default);
        return _w.Store.Seed(new BusinessRegistrationDocument { DocumentId=Guid.NewGuid(),RegistrationId=registration.RegistrationId,DocumentType="ESTABLISHMENT",FileName="decision.png",ObjectKey=stored.ObjectKey,ChecksumSha256=stored.ChecksumSha256,ContentType=stored.ContentType,UploadedAt=TestData.Now });
    }

    private Task<BusinessRegistrationDocumentView> Upload(BusinessRegistration row) =>
        new UploadRegistrationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Files, _w.Store).Handle(new(row.RegistrationId, row.Version, "ESTABLISHMENT", "decision.png", "image/png", new MemoryStream(FakeDocuments.Png)), default);

    [Fact, UnitCase("FN-019-01", "UTCID02", "N", Pre = "Draft registration at version 2; type ESTABLISHMENT active", Input = "Upload a valid PNG document",
        Return = "Document stored; dossier version 3", Exception = "None")]
    public async Task FN019_01_UTCID02_UploadsVettedDocumentAndAdvancesDossierVersion()
    {
        var row = _w.Seed();
        _w.Store.Seed(TestData.DocumentType());

        var result = await Upload(row);

        Assert.Equal("ESTABLISHMENT", result.DocumentType);
        Assert.Equal(3, _w.Store.Rows<BusinessRegistration>().Single().Version);
        Assert.Single(_w.Store.Rows<BusinessRegistrationDocument>());
        Assert.Equal(1, _w.Store.Saves);
    }
}
