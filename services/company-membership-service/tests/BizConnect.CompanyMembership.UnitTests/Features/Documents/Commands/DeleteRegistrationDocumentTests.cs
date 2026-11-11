using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands;

// FN-019-01 Create, save and supplement registration applications
public sealed class DeleteRegistrationDocumentTests
{
    private readonly RegistrationWorld _w = new();
    private async Task<BusinessRegistrationDocument> Evidence(BusinessRegistration registration)
    {
        _w.Store.Seed(TestData.DocumentType());
        using var bytes=new MemoryStream(FakeDocuments.Png); var stored=await _w.Files.PutAsync("registration",registration.RegistrationId,bytes,"image/png",default);
        return _w.Store.Seed(new BusinessRegistrationDocument { DocumentId=Guid.NewGuid(),RegistrationId=registration.RegistrationId,DocumentType="ESTABLISHMENT",FileName="decision.png",ObjectKey=stored.ObjectKey,ChecksumSha256=stored.ChecksumSha256,ContentType=stored.ContentType,UploadedAt=TestData.Now });
    }

    private Task Delete(BusinessRegistration row, BusinessRegistrationDocument file) =>
        new DeleteRegistrationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Clock, _w.Files, _w.Store).Handle(new(row.RegistrationId, file.DocumentId, new() { Version = row.Version }), default);

    [Fact, UnitCase("FN-019-01", "UTCID01", "N", Pre = "Draft registration with one uploaded document", Input = "Delete the document",
        Return = "Document row removed and the stored file deleted after commit", Exception = "None")]
    public async Task FN019_01_UTCID01_DeletesDraftEvidenceAfterMetadataCommit()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        await Delete(row, file);

        Assert.Empty(_w.Store.Rows<BusinessRegistrationDocument>());
        Assert.Contains(file.ObjectKey, _w.Files.Deleted);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-019-01", "UTCID04", "A", Pre = "Registration APPROVED with one document", Input = "Delete the document",
        Return = "Document and file kept", Exception = "BusinessException 409 REGISTRATION_NOT_EDITABLE")]
    public async Task FN019_01_UTCID04_ApprovedDossierDocumentsCannotBeDeleted()
    {
        var row = _w.Seed(BusinessRegistrationStatus.APPROVED);

        var file = await Evidence(row);

        await Expect.Failure(() => Delete(row, file), "REGISTRATION_NOT_EDITABLE");
        Assert.Single(_w.Store.Rows<BusinessRegistrationDocument>());
        Assert.Empty(_w.Files.Deleted);
    }
}
