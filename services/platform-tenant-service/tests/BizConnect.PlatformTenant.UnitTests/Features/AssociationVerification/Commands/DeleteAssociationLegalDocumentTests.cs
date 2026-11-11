using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.DeleteAssociationLegalDocument;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-012-04 Submit and track the association legal dossier
public sealed class DeleteAssociationLegalDocumentTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Delete(LegalCase row, AssociationVerificationDocument file) =>
        new DeleteAssociationLegalDocumentCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, file.DocumentId, row.Version), default);

    [Fact, UnitCase("FN-012-04", "UTCID02", "N", Pre = "Draft dossier with one unsubmitted document", Input = "Delete the document",
        Return = "Document removed and file deleted", Exception = "None")]
    public async Task FN012_04_UTCID02_DeletesUnsubmittedEvidence()
    {
        var row = _w.Store.Seed();

        var file = await _w.Store.SeedDocument(row, _w.Files);
        await Delete(row, file);

        Assert.Empty(_w.Store.Documents);
        Assert.Contains(file.ObjectKey, _w.Files.Deleted);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-012-04", "UTCID09", "A", Pre = "Dossier NEED_MORE_INFO; document was submitted earlier", Input = "Delete that document",
        Return = "Document and file kept", Exception = "ConflictException")]
    public async Task FN012_04_UTCID09_RetainsPreviouslySubmittedEvidence()
    {
        var row = _w.Store.Seed(AssociationVerificationStatus.NEED_MORE_INFO);

        var file = await _w.Store.SeedDocument(row, _w.Files);
        row.SubmittedAt = file.UploadedAt;

        await Assert.ThrowsAsync<ConflictException>(() => Delete(row, file));
        Assert.Single(_w.Store.Documents);
        Assert.Empty(_w.Files.Deleted);
        Assert.Equal(0, _w.Store.Saves);
    }
}
