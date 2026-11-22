using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Queries.DownloadRegistrationDocument;

public sealed class DownloadRegistrationDocumentQueryHandlerTests
{
    private readonly RegistrationWorld _world = new();

    private Task<DocumentDownload> Handle(Guid regId, Guid docId, bool admin = false) =>
        new DownloadRegistrationDocumentQueryHandler(_world.Actions(), _world.Store, _world.Files).Handle(new(regId, docId, admin), default);

    [Fact]
    public async Task DownloadsRegistrationDocument()
    {
        var reg = _world.Seed();
        using var bytes = new MemoryStream(FakeDocuments.Png);
        var stored = await _world.Files.PutAsync("registration", reg.RegistrationId, bytes, "image/png", default);
        var doc = _world.Store.Seed(new BusinessRegistrationDocument
        {
            DocumentId = Guid.NewGuid(),
            RegistrationId = reg.RegistrationId,
            DocumentType = "ESTABLISHMENT",
            FileName = "decision.png",
            ObjectKey = stored.ObjectKey,
            ChecksumSha256 = stored.ChecksumSha256,
            ContentType = stored.ContentType,
            UploadedAt = TestData.Now
        });

        var result = await Handle(reg.RegistrationId, doc.DocumentId);

        Assert.Equal("decision.png", result.FileName);
    }

    [Fact]
    public async Task MissingDocumentThrowsNotFound()
    {
        var reg = _world.Seed();
        await Expect.Failure(() => Handle(reg.RegistrationId, Guid.NewGuid()), "DOCUMENT_NOT_FOUND");
    }
}
