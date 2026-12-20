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

    private Task<AssociationLegalView> Upload(long? version = null) =>
        new UploadAssociationLegalDocumentCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, version, "ESTABLISHMENT", "decision.jpg", "image/jpeg", TestData.SupportImage), default);

    [Fact]
    public async Task StartsInitialDossierAndStoresEvidence()
    {
        var result = await Upload();

        Assert.Equal(AssociationVerificationKind.INITIAL, result.Current!.Verification.Kind);
        Assert.Equal("ESTABLISHMENT", Assert.Single(result.Current.Documents).DocumentTypeCode);
        Assert.Equal((1, 1), (_w.Files.Puts, _w.Store.Saves));
    }

    [Fact]
    public async Task RejectsStaleDossierBeforeStorage()
    {
        _w.Store.Seed();

        await Assert.ThrowsAsync<ConflictException>(() => Upload(0));
        Assert.Empty(_w.Store.Documents);
        Assert.Equal((0, 0), (_w.Files.Puts, _w.Store.Saves));
    }

    [Fact]
    public async Task RejectsTwentyFirstDocument()
    {
        var row = _w.Store.Seed();

        for (var i = 0; i < 20; i++)
            await _w.Store.SeedDocument(row, _w.Files);

        await Assert.ThrowsAsync<ConflictException>(() => Upload(row.Version));
        Assert.Equal((20, 20, 0), (_w.Store.Documents.Count, _w.Files.Puts, _w.Store.Saves));
    }

    [Fact]
    public async Task SubmittedFilesStillInTheDossierCountAndRemovedOnesFreeTheirPlace()
    {
        var row = _w.Store.Seed(AssociationVerificationStatus.NEED_MORE_INFO, AssociationVerificationKind.REVERIFICATION);
        row.SubmittedAt = TestData.Now;
        for (var i = 0; i < 20; i++)
            await _w.Store.SeedDocument(row, _w.Files, row.SubmittedAt);

        var failure = await Assert.ThrowsAsync<ConflictException>(() => Upload(row.Version));
        Assert.Equal("LEGAL_DOCUMENT_LIMIT_REACHED", failure.Code);
        // The failed attempt rolled the store back; continue from the stored dossier.
        // All 20 are of one type: removing 16 leaves 4, so a fifth file of that type fits again.
        foreach (var removed in _w.Store.Documents.Take(16))
            removed.RemovedAt = TestData.Now.AddMinutes(1);
        var result = await Upload(_w.Store.Cases.Single().Version);

        // The removed file stays with the round the platform reviewed; only current files count.
        Assert.Equal((21, 5), (result.Current!.Documents.Count, result.Current.Documents.Count(x => x.RemovedAt is null)));
        Assert.True(_w.Store.Documents.Last().UploadedAt > TestData.Now);
    }

    [Fact]
    public async Task TwentyCurrentDocumentsBlockAnotherUploadWhateverWasRemoved()
    {
        var row = _w.Store.Seed(AssociationVerificationStatus.NEED_MORE_INFO, AssociationVerificationKind.REVERIFICATION);
        row.SubmittedAt = TestData.Now.AddDays(-1);
        for (var i = 0; i < 20; i++)
        {
            (await _w.Store.SeedDocument(row, _w.Files, row.SubmittedAt)).RemovedAt = TestData.Now;
            await _w.Store.SeedDocument(row, _w.Files);
        }

        var failure = await Assert.ThrowsAsync<ConflictException>(() => Upload(row.Version));

        Assert.Equal("LEGAL_DOCUMENT_LIMIT_REACHED", failure.Code);
        Assert.Equal(40, _w.Store.Documents.Count);
        Assert.Equal(40, _w.Files.Puts);
    }


    [Fact]
    public async Task ATypeTakesUpToFiveFilesInARound()
    {
        var row = _w.Store.Seed();
        for (var i = 0; i < 4; i++)
            await _w.Store.SeedDocument(row, _w.Files);

        await Upload(row.Version);
        var failure = await Assert.ThrowsAsync<ConflictException>(() => Upload(row.Version));

        Assert.Equal("DOCUMENT_TYPE_FILE_LIMIT_REACHED", failure.Code);
        Assert.Equal((5, 5), (_w.Store.Documents.Count, _w.Files.Puts));
    }

    [Fact]
    public async Task UnsupportedDocumentTypeThrows()
    {
        var handler = new UploadAssociationLegalDocumentCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog);
        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new(TestData.TenantId, null, "INVALID_TYPE", "decision.jpg", "image/jpeg", TestData.SupportImage), default));
    }

}
