using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands.DeleteRegistrationDocument;

public sealed class DeleteRegistrationDocumentCommandHandlerTests
{
    private readonly RegistrationWorld _w = new();
    private async Task<BusinessRegistrationDocument> Evidence(BusinessRegistration registration)
    {
        var type = TestData.DocumentType();
        type.IsRequired = true;
        _w.Store.Seed(type);
        using var bytes=new MemoryStream(FakeDocuments.Png); var stored=await _w.Files.PutAsync("registration",registration.RegistrationId,bytes,"image/png",default);
        return _w.Store.Seed(new BusinessRegistrationDocument { DocumentId=Guid.NewGuid(),RegistrationId=registration.RegistrationId,DocumentType="ESTABLISHMENT",FileName="decision.png",ObjectKey=stored.ObjectKey,ChecksumSha256=stored.ChecksumSha256,ContentType=stored.ContentType,UploadedAt=TestData.Now });
    }

    private Task Delete(BusinessRegistration row, BusinessRegistrationDocument file) =>
        new DeleteRegistrationDocumentCommandHandler(_w.Actions(), _w.Store, _w.Clock, _w.Files, _w.Store).Handle(new(row.RegistrationId, file.DocumentId, new() { Version = row.Version }), default);

    [Fact]
    public async Task DeletesDraftEvidenceAfterMetadataCommit()
    {
        var row = _w.Seed();

        var file = await Evidence(row);
        await Delete(row, file);

        Assert.Empty(_w.Store.Rows<BusinessRegistrationDocument>());
        Assert.Contains(file.ObjectKey, _w.Files.Deleted);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task FileReviewedInAnEarlierRoundIsKept()
    {
        var row = _w.Seed(BusinessRegistrationStatus.NEED_MORE_INFO);
        var file = await Evidence(row);
        row.SubmittedAt = TestData.Now;

        await Delete(row, file);

        Assert.Empty(_w.Files.Deleted);
        Assert.Empty(await RegistrationDocumentViews.ReadAsync(_w.Store, row.RegistrationId, default));
        var archived = Assert.Single(await RegistrationDocumentViews.ReadAsync(_w.Store, row.RegistrationId, default, includeHistory: true));
        Assert.Equal(file.DocumentId, archived.DocumentId);
        Assert.NotNull(archived.RemovedAt);
        Assert.False((await DocumentEvidence.ChecklistAsync(_w.Store, row.RegistrationId, default)).IsComplete);
    }

    [Fact]
    public async Task FileFirstSentOnResubmissionIsAlsoArchived()
    {
        var row = _w.Seed(BusinessRegistrationStatus.NEED_MORE_INFO);
        row.SubmittedAt = TestData.Now.AddDays(-3);
        var file = await Evidence(row);
        file.UploadedAt = TestData.Now.AddDays(-2);
        _w.Store.Seed(new BusinessRegistrationHistory
        {
            HistoryId = Guid.NewGuid(), RegistrationId = row.RegistrationId,
            ToStatus = BusinessRegistrationStatus.SUBMITTED, ChangedAt = TestData.Now.AddDays(-1)
        });
        await Delete(row, file);
        Assert.NotNull(Assert.Single(_w.Store.Rows<BusinessRegistrationDocument>()).RemovedAt);
        Assert.Empty(_w.Files.Deleted);
    }

    [Fact]
    public async Task FileOfTheCurrentRoundCanBeDeleted()
    {
        var row = _w.Seed(BusinessRegistrationStatus.NEED_MORE_INFO);
        var file = await Evidence(row);
        row.SubmittedAt = TestData.Now.AddMinutes(-5);

        await Delete(row, file);

        Assert.Empty(_w.Store.Rows<BusinessRegistrationDocument>());
    }

    [Fact]
    public async Task ApprovedDossierDocumentsCannotBeDeleted()
    {
        var row = _w.Seed(BusinessRegistrationStatus.APPROVED);

        var file = await Evidence(row);

        await Expect.Failure(() => Delete(row, file), "REGISTRATION_NOT_EDITABLE");
        Assert.Single(_w.Store.Rows<BusinessRegistrationDocument>());
        Assert.Empty(_w.Files.Deleted);
    }
}
