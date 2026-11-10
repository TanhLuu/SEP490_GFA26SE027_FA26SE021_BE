using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.DownloadVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-03 Supplement, withdraw or cancel a case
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

    [Fact, UnitCase("FN-022-03", "UTCID10", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_03_UTCID10_OwnerDownloadsScopedEvidence()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        var result = await Read(row, file);

        Assert.Equal(FakeDocuments.Png, result.Bytes);
        Assert.Equal(("verification", row.CaseId, file.ObjectKey), Assert.Single(_w.Files.Reads));
    }

    [Fact, UnitCase("FN-022-03", "UTCID11", "A", Pre = "Case belongs to another company", Input = "Valid request",
        Return = "No binary read", Exception = "BusinessException:404")]
    public async Task FN022_03_UTCID11_AnotherCompanyCaseIsHidden()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        row.CompanyId = Guid.NewGuid();

        await Expect.Failure(() => Read(row, file), "VERIFICATION_CASE_NOT_FOUND", status: 404);
        Assert.Empty(_w.Files.Reads);
    }
}
