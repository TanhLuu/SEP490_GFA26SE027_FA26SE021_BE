using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.UploadVerificationDocument;

public sealed class UploadVerificationDocumentCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private async Task<CompanyVerificationDocument> Evidence(CompanyVerificationCase row)
    {
        using var bytes = new MemoryStream(FakeDocuments.Png);
        var file = await _w.Files.PutAsync("verification", row.CaseId, bytes, "image/png", default);
        return _w.Store.Seed(new CompanyVerificationDocument { DocumentId = Guid.NewGuid(), CaseId = row.CaseId, DocumentType = "ESTABLISHMENT", FileName = "decision.png", ContentType = file.ContentType, ObjectKey = file.ObjectKey, ChecksumSha256 = file.ChecksumSha256, UploadedAt = TestData.Now });
    }

    private Task<CompanyVerificationDocumentView> Upload(CompanyVerificationCase row, long? version = null, string docType = "ESTABLISHMENT", string fileName = "certificate.png") =>
        new UploadVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files, _w.Store).Handle(new(TestData.CompanyId, row.CaseId, version ?? row.Version, docType, fileName, "image/png", new MemoryStream(FakeDocuments.Png)), default);

    private Task<CompanyVerificationDocumentView> Upload(Guid caseId, long version, string docType, string fileName) =>
        new UploadVerificationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files, _w.Store).Handle(new(TestData.CompanyId, caseId, version, docType, fileName, "image/png", new MemoryStream(FakeDocuments.Png)), default);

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

    [Fact]
    public async Task SubmittedFilesStillInTheDossierCountAndRemovedOnesFreeTheirPlace()
    {
        var row = _w.Seed(kind: VerificationCaseKind.REVERIFICATION);
        row.SubmittedAt = TestData.Now;
        var kept = new List<CompanyVerificationDocument>();
        for (var i = 0; i < 20; i++)
        {
            var file = await Evidence(row);
            file.DocumentType = $"OTHER_{i}";
            kept.Add(file);
        }

        await Expect.Failure(() => Upload(row), "DOCUMENT_LIMIT_REACHED");
        // The failed attempt rolled the store back, so mark the stored row.
        _w.Store.Rows<CompanyVerificationDocument>().Single(x => x.DocumentId == kept[0].DocumentId).RemovedAt = TestData.Now.AddMinutes(1);
        var uploaded = await Upload(row);

        // The removed file stays as evidence of the reviewed round; only current files count.
        Assert.Equal((21, 20), (_w.Store.Rows<CompanyVerificationDocument>().Count(), _w.Store.Rows<CompanyVerificationDocument>().Count(x => x.RemovedAt == null)));
        Assert.True(uploaded.UploadedAt > row.SubmittedAt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TwentyDocumentsInTheCurrentRoundStillBlockAnotherType(bool hasHistory)
    {
        var row = _w.Seed();
        if (hasHistory)
        {
            row.SubmittedAt = TestData.Now.AddDays(-1);
            for (var i = 0; i < 20; i++)
            {
                var old = await Evidence(row);
                old.UploadedAt = row.SubmittedAt.Value;
                old.RemovedAt = TestData.Now;
            }
        }
        for (var i = 0; i < 20; i++)
        {
            var current = await Evidence(row);
            current.DocumentType = $"OTHER_{i}";
        }

        await Expect.Failure(() => Upload(row), "DOCUMENT_LIMIT_REACHED");

        Assert.Equal(hasHistory ? 40 : 20, _w.Store.Rows<CompanyVerificationDocument>().Count());
        Assert.Single(_w.Files.Deleted);
    }

    [Fact]
    public async Task MissingCaseThrows()
    {
        _w.Store.Seed(TestData.DocumentType());
        await Expect.Failure(() => Upload(Guid.NewGuid(), 1, "ESTABLISHMENT", "certificate.png"), "VERIFICATION_CASE_NOT_FOUND");
    }

    [Fact]
    public async Task EmptyFileNameThrows()
    {
        var k = _w.Seed();
        await Expect.Failure(() => Upload(k, fileName: ""), "INVALID_DOCUMENT_METADATA");
    }
}
