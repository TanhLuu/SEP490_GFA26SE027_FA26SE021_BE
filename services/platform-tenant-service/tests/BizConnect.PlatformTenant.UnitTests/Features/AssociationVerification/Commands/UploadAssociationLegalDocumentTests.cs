using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.UploadAssociationLegalDocument;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-012-04 Submit and track the association legal dossier
public sealed class UploadAssociationLegalDocumentTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Upload(long? version = null) =>
        new UploadAssociationLegalDocumentCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, version, "ESTABLISHMENT", "decision.jpg", "image/jpeg", TestData.SupportImage), default);

    [Fact, UnitCase("FN-012-04", "UTCID04", "N", Pre = "Association without a legal dossier", Input = "AA uploads an ESTABLISHMENT document",
        Return = "Initial dossier started with the document; file stored once", Exception = "None")]
    public async Task FN012_04_UTCID04_StartsInitialDossierAndStoresEvidence()
    {
        var result = await Upload();

        Assert.Equal(AssociationVerificationKind.INITIAL, result.Current!.Verification.Kind);
        Assert.Equal("ESTABLISHMENT", Assert.Single(result.Current.Documents).DocumentTypeCode);
        Assert.Equal((1, 1), (_w.Files.Puts, _w.Store.Saves));
    }

    [Fact, UnitCase("FN-012-04", "UTCID11", "A", Pre = "Dossier version 1", Input = "Version 0",
        Return = "No file stored", Exception = "ConflictException")]
    public async Task FN012_04_UTCID11_RejectsStaleDossierBeforeStorage()
    {
        _w.Store.Seed();

        await Assert.ThrowsAsync<ConflictException>(() => Upload(0));
        Assert.Empty(_w.Store.Documents);
        Assert.Equal((0, 0), (_w.Files.Puts, _w.Store.Saves));
    }

    [Fact, UnitCase("FN-012-04", "UTCID13", "B", Pre = "Twenty documents exist", Input = "Twenty-first document",
        Return = "No extra file or save", Exception = "ConflictException")]
    public async Task FN012_04_UTCID13_RejectsTwentyFirstDocument()
    {
        var row = _w.Store.Seed();

        for (var i = 0; i < 20; i++)
            await _w.Store.SeedDocument(row, _w.Files);

        await Assert.ThrowsAsync<ConflictException>(() => Upload(row.Version));
        Assert.Equal((20, 20, 0), (_w.Store.Documents.Count, _w.Files.Puts, _w.Store.Saves));
    }
}
