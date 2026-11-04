using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.DeleteVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-03 Supplement, withdraw or cancel a case
public sealed class DeleteVerificationDocumentTests
{
    private readonly VerificationWorld _w = new();
    private async Task<CompanyVerificationDocument> Evidence(CompanyVerificationCase row)
    {
        using var bytes=new MemoryStream(FakeDocuments.Png); var file=await _w.Files.PutAsync("verification",row.CaseId,bytes,"image/png",default);
        return _w.Store.Seed(new CompanyVerificationDocument { DocumentId=Guid.NewGuid(),CaseId=row.CaseId,DocumentType="ESTABLISHMENT",FileName="decision.png",ContentType=file.ContentType,ObjectKey=file.ObjectKey,ChecksumSha256=file.ChecksumSha256,UploadedAt=TestData.Now });
    }

    private Task Delete(CompanyVerificationCase row, CompanyVerificationDocument file) =>
        new DeleteVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files).Handle(new(TestData.CompanyId, row.CaseId, file.DocumentId, new() { Version = row.Version }), default);

    [Fact, UnitCase("FN-022-03", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_03_UTCID03_DeletesUnsubmittedEvidenceAfterSavingMetadata()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        await Delete(row, file);

        Assert.Empty(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Contains(file.ObjectKey, _w.Files.Deleted);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-03", "UTCID04", "A", Pre = "File was submitted in previous round", Input = "Valid request",
        Return = "Evidence retained", Exception = "BusinessException:409")]
    public async Task FN022_03_UTCID04_ReviewedEvidenceCannotBeRemoved()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        row.SubmittedAt = file.UploadedAt;

        await Expect.Failure(() => Delete(row, file), "DOCUMENT_ALREADY_SUBMITTED");
        Assert.Single(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Empty(_w.Files.Deleted);
        Assert.Equal(0, _w.Store.Saves);
    }
}
