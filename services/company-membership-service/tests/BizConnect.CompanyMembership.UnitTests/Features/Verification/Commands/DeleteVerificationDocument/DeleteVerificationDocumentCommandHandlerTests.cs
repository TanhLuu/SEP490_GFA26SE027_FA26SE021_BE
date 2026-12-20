using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.DeleteVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.DeleteVerificationDocument;

/// <summary>
/// Unsubmitted verification documents are removed after saving metadata; reviewed files are archived as evidence and cannot be deleted.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DeleteVerificationDocumentCommandHandlerTests
{
    private readonly VerificationWorld _w = new();
    private async Task<CompanyVerificationDocument> Evidence(CompanyVerificationCase row)
    {
        using var bytes = new MemoryStream(FakeDocuments.Png); var file = await _w.Files.PutAsync("verification", row.CaseId, bytes, "image/png", default);
        return _w.Store.Seed(new CompanyVerificationDocument
        {
            DocumentId = Guid.NewGuid(),
            CaseId = row.CaseId,
            DocumentType = "ESTABLISHMENT",
            FileName = "decision.png",
            ContentType = file.ContentType,
            ObjectKey = file.ObjectKey,
            ChecksumSha256 = file.ChecksumSha256,
            UploadedAt = TestData.Now
        });
    }

    private Task Delete(CompanyVerificationCase row, CompanyVerificationDocument file) =>
        new DeleteVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files).Handle(new(TestData.CompanyId, row.CaseId, file.DocumentId, new() { Version = row.Version }), default);

    [Trait("Type", "N")]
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

    [Trait("Type", "N")]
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
        await Expect.Failure(() => Delete(row, file), "DOCUMENT_NOT_FOUND", 404);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task SubmittedCaseCannotDeleteDocument()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);
        var file = await Evidence(row);

        await Expect.Failure(() => Delete(row, file), "VERIFICATION_CASE_NOT_EDITABLE", 409);
        Assert.Single(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Empty(_w.Files.Deleted);
        Assert.Equal(0, _w.Store.Saves);
    }
}
