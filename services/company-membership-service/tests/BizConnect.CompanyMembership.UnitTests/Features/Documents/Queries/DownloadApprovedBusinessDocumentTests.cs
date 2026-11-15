using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Queries;

// FN-019-01 Create, save and supplement registration applications
public sealed class DownloadApprovedBusinessDocumentTests
{
    private readonly MembershipApplicationWorld _w = new();
    private async Task<BusinessRegistrationDocument> Evidence()
    {
        var registration=_w.Store.Rows<BusinessRegistration>().Single(); using var bytes=new MemoryStream(FakeDocuments.Png); var stored=await _w.Files.PutAsync("registration",registration.RegistrationId,bytes,"image/png",default);
        return _w.Store.Seed(new BusinessRegistrationDocument { DocumentId=Guid.NewGuid(),RegistrationId=registration.RegistrationId,DocumentType="ESTABLISHMENT",FileName="decision.png",ObjectKey=stored.ObjectKey,ContentType=stored.ContentType,ChecksumSha256=stored.ChecksumSha256,UploadedAt=TestData.Now });
    }

    [Fact, UnitCase("FN-019-01", "UTCID03", "N", Pre = "Submitted application with a dossier document", Input = "AA downloads the document",
        Return = "File bytes returned", Exception = "None")]
    public async Task FN019_01_UTCID03_AssociationReadsSubmittedBusinessDossier()
    {
        var row = _w.Seed();

        var file = await Evidence();
        var result = await new DownloadApprovedBusinessDocumentQueryHandler(_w.Actions(), _w.Store, _w.Files).Handle(new(row.ApplicationId, file.DocumentId, TestData.TenantId), default);

        Assert.Equal(FakeDocuments.Png, result.Bytes);
        Assert.Single(_w.Files.Reads);
    }

    [Fact, UnitCase("FN-025-03", "UTCID06", "A", Pre = "Application WITHDRAWN; dossier document exists", Input = "AA opens the document",
        Return = "No file is read", Exception = "BusinessException:403 JOIN_REQUEST_WITHDRAWN")]
    public async Task FN025_03_UTCID06_AssociationCannotReadDossierAfterWithdrawal()
    {
        var row = _w.Seed(MembershipApplicationStatus.WITHDRAWN);
        var file = await Evidence();

        await Expect.Failure(() => new DownloadApprovedBusinessDocumentQueryHandler(_w.Actions(), _w.Store, _w.Files).Handle(new(row.ApplicationId, file.DocumentId, TestData.TenantId), default), "JOIN_REQUEST_WITHDRAWN");
        Assert.Empty(_w.Files.Reads);
    }
}
