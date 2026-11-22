using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands.UploadRegistrationDocument;

public sealed class UploadRegistrationDocumentCommandHandlerTests
{
    private readonly RegistrationWorld _w = new();

    private Task<BusinessRegistrationDocumentView> Upload(BusinessRegistration row, string docType = "ESTABLISHMENT") =>
        new UploadRegistrationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Files, _w.Store).Handle(new(row.RegistrationId, row.Version, docType, "decision.png", "image/png", new MemoryStream(FakeDocuments.Png)), default);

    private Task<BusinessRegistrationDocumentView> Upload(Guid id, long version, string docType) =>
        new UploadRegistrationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Files, _w.Store).Handle(new(id, version, docType, "decision.png", "image/png", new MemoryStream(FakeDocuments.Png)), default);

    [Fact]
    public async Task UploadsVettedDocumentAndAdvancesDossierVersion()
    {
        var row = _w.Seed();
        _w.Store.Seed(TestData.DocumentType());

        var result = await Upload(row);

        Assert.Equal("ESTABLISHMENT", result.DocumentType);
        Assert.Equal(3, _w.Store.Rows<BusinessRegistration>().Single().Version);
        Assert.Single(_w.Store.Rows<BusinessRegistrationDocument>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task MissingRegistrationThrows()
    {
        _w.Store.Seed(TestData.DocumentType());
        await Expect.Failure(() => Upload(Guid.NewGuid(), 1, "ESTABLISHMENT"), "REGISTRATION_NOT_FOUND");
    }
}
