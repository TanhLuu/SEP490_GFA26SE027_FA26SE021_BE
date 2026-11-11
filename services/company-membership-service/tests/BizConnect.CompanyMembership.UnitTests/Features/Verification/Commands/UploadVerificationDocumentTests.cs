using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-03 Supplement, withdraw or cancel a dossier by status
public sealed class UploadVerificationDocumentTests
{
    private readonly VerificationWorld _w = new();
    private async Task<CompanyVerificationDocument> Evidence(CompanyVerificationCase row)
    {
        using var bytes=new MemoryStream(FakeDocuments.Png); var file=await _w.Files.PutAsync("verification",row.CaseId,bytes,"image/png",default);
        return _w.Store.Seed(new CompanyVerificationDocument { DocumentId=Guid.NewGuid(),CaseId=row.CaseId,DocumentType="ESTABLISHMENT",FileName="decision.png",ContentType=file.ContentType,ObjectKey=file.ObjectKey,ChecksumSha256=file.ChecksumSha256,UploadedAt=TestData.Now });
    }

    private Task<CompanyVerificationDocumentView> Upload(CompanyVerificationCase row, long? version = null) =>
        new UploadVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files, _w.Store).Handle(new(TestData.CompanyId, row.CaseId, version ?? row.Version, "ESTABLISHMENT", "certificate.png", "image/png", new MemoryStream(FakeDocuments.Png)), default);

    [Fact, UnitCase("FN-022-03", "UTCID07", "A", Pre = "Document of type ESTABLISHMENT already uploaded in this round", Input = "Upload the same type again",
        Return = "Existing document kept; extra file removed", Exception = "BusinessException 409 DOCUMENT_TYPE_ALREADY_UPLOADED")]
    public async Task FN022_03_UTCID07_DuplicateTypeInSameRoundIsRejected()
    {
        var row = _w.Seed();

        await Evidence(row);

        await Expect.Failure(() => Upload(row), "DOCUMENT_TYPE_ALREADY_UPLOADED");
        Assert.Single(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Single(_w.Files.Objects);
        Assert.Single(_w.Files.Deleted);
    }
}
