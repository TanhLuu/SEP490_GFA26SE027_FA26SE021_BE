using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.UploadVerificationDocument;

/// <summary>
/// Verification documents are accepted only for an awaiting-owner case and a requested or change-request type, enforcing five files per type and twenty current files per dossier.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UploadVerificationDocumentCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private async Task<CompanyVerificationDocument> Evidence(CompanyVerificationCase row)
    {
        using var bytes = new MemoryStream(FakeDocuments.Png);
        var file = await _w.Files.PutAsync("verification", row.CaseId, bytes, "image/png", default);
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

    private Task<CompanyVerificationDocumentView> Upload(CompanyVerificationCase row, long? version = null, string docType = "ESTABLISHMENT", string fileName = "certificate.png") =>
        new UploadVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files, _w.Store).Handle(new(TestData.CompanyId, row.CaseId, version ?? row.Version, docType, fileName, "image/png", new MemoryStream(FakeDocuments.Png)), default);

    private Task<CompanyVerificationDocumentView> Upload(Guid caseId, long version, string docType, string fileName) =>
        new UploadVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files, _w.Store).Handle(new(TestData.CompanyId, caseId, version, docType, fileName, "image/png", new MemoryStream(FakeDocuments.Png)), default);

    [Trait("Type", "B")]
    [Fact]
    public async Task FifthFileOfATypeInTheSameRoundIsAccepted()
    {
        var row = _w.Seed();
        for (var i = 0; i < 4; i++)
            await Evidence(row);

        await Upload(row);

        Assert.Equal(5, _w.Store.Rows<CompanyVerificationDocument>().Count(x => x.DocumentType == "ESTABLISHMENT"));
        Assert.Empty(_w.Files.Deleted);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task SixthFileOfATypeInTheSameRoundIsRejected()
    {
        var row = _w.Seed();
        for (var i = 0; i < 5; i++)
            await Evidence(row);

        await Expect.Failure(() => Upload(row), "DOCUMENT_TYPE_FILE_LIMIT_REACHED");
        Assert.Equal(5, _w.Store.Rows<CompanyVerificationDocument>().Count());
        Assert.Equal(5, _w.Files.Objects.Count);
        Assert.Single(_w.Files.Deleted);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnrequestedDocumentTypeIsRejected()
    {
        var row = _w.Seed(kind: VerificationCaseKind.REVERIFICATION);
        _w.Store.Seed(TestData.DocumentType("LICENSE"));

        await Expect.Failure(() => Upload(row, docType: "LICENSE"), "DOCUMENT_TYPE_NOT_REQUESTED", 409);
        Assert.Empty(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Empty(_w.Files.Objects);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task FirstRequestedDocumentIsStoredAgainstItsCase()
    {
        var row = _w.Seed();

        var result = await Upload(row);

        var saved = Assert.Single(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Equal((row.CaseId, "ESTABLISHMENT", "certificate.png"), (saved.CaseId, saved.DocumentType, saved.FileName));
        Assert.Equal(saved.DocumentId, result.DocumentId);
        Assert.Equal(saved.ObjectKey, result.ObjectKey);
        Assert.Single(_w.Files.Objects);
        Assert.Empty(_w.Files.Deleted);
    }
}
