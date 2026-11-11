using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.DownloadVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-03 Supplement, withdraw or cancel a dossier by status
public sealed class DownloadVerificationDocumentTests
{
    private readonly VerificationWorld _w = new();
    private async Task<CompanyVerificationDocument> Evidence(CompanyVerificationCase row)
    {
        using var bytes=new MemoryStream(FakeDocuments.Png); var file=await _w.Files.PutAsync("verification",row.CaseId,bytes,"image/png",default);
        return _w.Store.Seed(new CompanyVerificationDocument { DocumentId=Guid.NewGuid(),CaseId=row.CaseId,DocumentType="ESTABLISHMENT",FileName="decision.png",ContentType=file.ContentType,ObjectKey=file.ObjectKey,ChecksumSha256=file.ChecksumSha256,UploadedAt=TestData.Now });
    }

    private Task<DocumentDownload> Read(CompanyVerificationCase row, CompanyVerificationDocument file) =>
        new DownloadVerificationDocumentQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Files).Handle(new(row.CaseId, file.DocumentId, TestData.CompanyId), default);

    [Fact, UnitCase("FN-022-03", "UTCID08", "A", Pre = "Change case belongs to another company", Input = "Download its document",
        Return = "No file read", Exception = "BusinessException 404 VERIFICATION_CASE_NOT_FOUND")]
    public async Task FN022_03_UTCID08_AnotherCompanyCaseIsHidden()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        row.CompanyId = Guid.NewGuid();

        await Expect.Failure(() => Read(row, file), "VERIFICATION_CASE_NOT_FOUND", status: 404);
        Assert.Empty(_w.Files.Reads);
    }
}
