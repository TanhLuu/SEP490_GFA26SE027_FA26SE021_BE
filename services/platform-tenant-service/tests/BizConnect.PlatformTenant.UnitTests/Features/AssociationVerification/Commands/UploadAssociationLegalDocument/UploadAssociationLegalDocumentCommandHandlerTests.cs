using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.UploadAssociationLegalDocument;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.UploadAssociationLegalDocument;

/// <summary>
/// Validate version and document type before storage. Count current files against the twenty-file and five-
/// per-type limits.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UploadAssociationLegalDocumentCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Upload(long? version = null, Guid? verificationId = null) =>
        new UploadAssociationLegalDocumentCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, verificationId, version, "ESTABLISHMENT", "decision.jpg", "image/jpeg", TestData.SupportImage), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task StartsInitialDossierAndStoresEvidence()
    {
        var result = await Upload();

        Assert.Equal(AssociationVerificationKind.INITIAL, result.Current!.Verification.Kind);
        Assert.Equal("ESTABLISHMENT", Assert.Single(result.Current.Documents).DocumentTypeCode);
        Assert.Equal((1, 1), (_w.Files.Puts, _w.Store.Saves));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsTwentyFirstDocument()
    {
        var row = _w.Store.Seed();

        for (var i = 0; i < 20; i++)
            await _w.Store.SeedDocument(row, _w.Files);

        await Assert.ThrowsAsync<ConflictException>(() => Upload(row.Version, row.VerificationId));
        Assert.Equal((20, 20, 0), (_w.Store.Documents.Count, _w.Files.Puts, _w.Store.Saves));
    }


    [Trait("Type", "B")]
    [Fact]
    public async Task ATypeTakesUpToFiveFilesInARound()
    {
        var row = _w.Store.Seed();
        for (var i = 0; i < 4; i++)
            await _w.Store.SeedDocument(row, _w.Files);

        await Upload(row.Version, row.VerificationId);
        var failure = await Assert.ThrowsAsync<ConflictException>(() => Upload(row.Version, row.VerificationId));

        Assert.Equal("DOCUMENT_TYPE_FILE_LIMIT_REACHED", failure.Code);
        Assert.Equal((5, 5), (_w.Store.Documents.Count, _w.Files.Puts));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnsupportedDocumentTypeThrows()
    {
        var handler = new UploadAssociationLegalDocumentCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog);
        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new(TestData.TenantId, null, null, "INVALID_TYPE", "decision.jpg", "image/jpeg", TestData.SupportImage), default));
    }
}
