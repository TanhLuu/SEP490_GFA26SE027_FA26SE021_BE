using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.DownloadVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries.DownloadVerificationDocument;

public sealed class DownloadVerificationDocumentQueryHandlerTests
{
    private readonly VerificationWorld _w = new();
    private async Task<CompanyVerificationDocument> Evidence(CompanyVerificationCase row)
    {
        using var bytes=new MemoryStream(FakeDocuments.Png); var file=await _w.Files.PutAsync("verification",row.CaseId,bytes,"image/png",default);
        return _w.Store.Seed(new CompanyVerificationDocument { DocumentId=Guid.NewGuid(),CaseId=row.CaseId,DocumentType="ESTABLISHMENT",FileName="decision.png",ContentType=file.ContentType,ObjectKey=file.ObjectKey,ChecksumSha256=file.ChecksumSha256,UploadedAt=TestData.Now });
    }

    private Task<DocumentDownload> Read(CompanyVerificationCase row, CompanyVerificationDocument file) =>
        new DownloadVerificationDocumentQueryHandler(_w.Store, _w.Actor, _w.Files).Handle(new(row.CaseId, file.DocumentId, TestData.CompanyId), default);

    [Fact]
    public async Task AnotherCompanyCaseIsHidden()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        row.CompanyId = Guid.NewGuid();

        await Expect.Failure(() => Read(row, file), "VERIFICATION_CASE_NOT_FOUND", status: 404);
        Assert.Empty(_w.Files.Reads);
    }
}
