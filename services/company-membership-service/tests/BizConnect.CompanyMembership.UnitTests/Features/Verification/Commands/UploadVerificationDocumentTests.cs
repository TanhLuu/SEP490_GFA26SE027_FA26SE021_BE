using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-03 Supplement, withdraw or cancel a case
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

    [Fact, UnitCase("FN-022-03", "UTCID09", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_03_UTCID09_AddsEvidenceAndAdvancesCaseVersion()
    {
        var row = _w.Seed();

        var result = await Upload(row);

        Assert.Equal(row.CaseId, result.CaseId);
        Assert.Single(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Equal(3, _w.Store.Rows<CompanyVerificationCase>().Single().Version);
        Assert.Equal(1, _w.Files.Puts);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-03", "UTCID10", "A", Pre = "Valid stored state", Input = "Old case version",
        Return = "Uploaded orphan removed", Exception = "BusinessException:409")]
    public async Task FN022_03_UTCID10_StaleUploadRemovesUncommittedBinary()
    {
        var row = _w.Seed();

        await Expect.Failure(() => Upload(row, 1), "CONCURRENCY_CONFLICT");
        Assert.Empty(_w.Files.Objects);
        Assert.Single(_w.Files.Deleted);
        Assert.Empty(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-03", "UTCID11", "A", Pre = "Same type uploaded in current round", Input = "Valid request",
        Return = "Existing evidence retained; extra binary removed", Exception = "BusinessException:409")]
    public async Task FN022_03_UTCID11_DuplicateTypeInSameRoundIsRejected()
    {
        var row = _w.Seed();

        await Evidence(row);

        await Expect.Failure(() => Upload(row), "DOCUMENT_TYPE_ALREADY_UPLOADED");
        Assert.Single(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Single(_w.Files.Objects);
        Assert.Single(_w.Files.Deleted);
    }
}
