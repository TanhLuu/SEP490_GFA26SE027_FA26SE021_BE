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
    public async Task DuplicateTypeInSameRoundIsRejected()
    {
        var row = _w.Seed();

        await Evidence(row);

        await Expect.Failure(() => Upload(row), "DOCUMENT_TYPE_ALREADY_UPLOADED");
        Assert.Single(_w.Store.Rows<CompanyVerificationDocument>());
        Assert.Single(_w.Files.Objects);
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
