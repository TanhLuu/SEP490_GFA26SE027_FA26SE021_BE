using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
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
    public async Task ATypeTakesUpToFiveFiles()
    {
        _w.Seed();
        _w.Store.Seed(TestData.DocumentType());
        for (var i = 0; i < 5; i++)
            await Upload(_w.Store.Rows<BusinessRegistration>().Single());

        await Expect.Failure(() => Upload(_w.Store.Rows<BusinessRegistration>().Single()), "DOCUMENT_TYPE_FILE_LIMIT_REACHED");

        Assert.Equal(5, _w.Store.Rows<BusinessRegistrationDocument>().Count());
    }

    [Fact]
    public async Task RetainedFilesCountTowardsTheTypeLimitAndRemovedOnesFreeSpace()
    {
        var row = _w.Seed(BusinessRegistrationStatus.NEED_MORE_INFO);
        row.SubmittedAt = TestData.Now;
        _w.Store.Seed(TestData.DocumentType());
        for (var i = 0; i < 5; i++)
            await Upload(_w.Store.Rows<BusinessRegistration>().Single());

        await Expect.Failure(() => Upload(_w.Store.Rows<BusinessRegistration>().Single()), "DOCUMENT_TYPE_FILE_LIMIT_REACHED");
        _w.Store.Rows<BusinessRegistrationDocument>().First().RemovedAt = TestData.Now;
        await Upload(_w.Store.Rows<BusinessRegistration>().Single());
        Assert.Equal(5, _w.Store.Rows<BusinessRegistrationDocument>().Count(d => d.RemovedAt is null));
    }

    [Fact]
    public async Task TwoRetainedFilesLeaveEighteenSlots()
    {
        var row = _w.Seed(BusinessRegistrationStatus.NEED_MORE_INFO);
        for (var i = 0; i < 5; i++)
            _w.Store.Seed(TestData.DocumentType($"TYPE_{i}"));
        for (var i = 0; i < 20; i++)
        {
            if (i == 2)
                _w.Store.Rows<BusinessRegistration>().Single().SubmittedAt = TestData.Now;
            await Upload(_w.Store.Rows<BusinessRegistration>().Single(), $"TYPE_{i / 5}");
        }
        await Expect.Failure(() => Upload(_w.Store.Rows<BusinessRegistration>().Single(), "TYPE_4"), "REGISTRATION_DOCUMENT_COUNT_LIMIT");
        Assert.Equal(20, _w.Store.Rows<BusinessRegistrationDocument>().Count());
    }

    [Fact]
    public async Task MissingRegistrationThrows()
    {
        _w.Store.Seed(TestData.DocumentType());
        await Expect.Failure(() => Upload(Guid.NewGuid(), 1, "ESTABLISHMENT"), "REGISTRATION_NOT_FOUND");
    }
}
