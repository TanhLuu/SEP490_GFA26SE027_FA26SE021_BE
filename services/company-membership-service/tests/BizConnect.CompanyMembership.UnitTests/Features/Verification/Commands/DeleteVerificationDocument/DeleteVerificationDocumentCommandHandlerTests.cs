using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.DeleteVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.DeleteVerificationDocument;

public sealed class DeleteVerificationDocumentCommandHandlerTests
{
    private readonly VerificationWorld _w = new();
    private async Task<CompanyVerificationDocument> Evidence(CompanyVerificationCase row)
    {
        using var bytes=new MemoryStream(FakeDocuments.Png); var file=await _w.Files.PutAsync("verification",row.CaseId,bytes,"image/png",default);
        return _w.Store.Seed(new CompanyVerificationDocument { DocumentId=Guid.NewGuid(),CaseId=row.CaseId,DocumentType="ESTABLISHMENT",FileName="decision.png",ContentType=file.ContentType,ObjectKey=file.ObjectKey,ChecksumSha256=file.ChecksumSha256,UploadedAt=TestData.Now });
    }

    private Task Delete(CompanyVerificationCase row, CompanyVerificationDocument file) =>
        new DeleteVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files).Handle(new(TestData.CompanyId, row.CaseId, file.DocumentId, new() { Version = row.Version }), default);

    [Fact]
    public async Task DeletesUnsubmittedEvidenceAfterSavingMetadata()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        await Delete(row, file);

        Assert.Empty(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Contains(file.ObjectKey, _w.Files.Deleted);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task AReviewedFileLeavesTheDossierButStaysAsEvidence()
    {
        var row = _w.Seed(kind: Domain.Enums.VerificationCaseKind.REVERIFICATION);
        var file = await Evidence(row);
        row.SubmittedAt = TestData.Now;

        await Delete(row, file);

        Assert.Equal((_w.Clock.GetUtcNow(), file.ObjectKey), (Assert.Single(_w.Store.Rows<CompanyVerificationDocument>()).RemovedAt!.Value, file.ObjectKey));
        Assert.Empty(_w.Files.Deleted);
        // Already removed: it is no longer in the dossier to remove again.
        await Assert.ThrowsAnyAsync<Exception>(() => Delete(row, file));
    }

    [Fact]
    public async Task MissingDocumentThrows()
    {
        var row = _w.Seed();
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new DeleteVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files).Handle(new(TestData.CompanyId, row.CaseId, Guid.NewGuid(), new() { Version = row.Version }), default));
    }

    [Fact]
    public async Task MissingCaseThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new DeleteVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files).Handle(new(TestData.CompanyId, Guid.NewGuid(), Guid.NewGuid(), new() { Version = 1 }), default));
    }

}
