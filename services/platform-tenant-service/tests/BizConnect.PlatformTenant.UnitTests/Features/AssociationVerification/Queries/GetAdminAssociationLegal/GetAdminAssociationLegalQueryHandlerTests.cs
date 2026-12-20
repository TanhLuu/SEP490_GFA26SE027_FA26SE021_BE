using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAdminAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries.GetAdminAssociationLegal;

/// <summary>
/// Show only evidence submitted for review in the history, including a marker for removed files.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetAdminAssociationLegalQueryHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task ReturnsDossierAndChecklist()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed();

        await _w.Store.SeedDocument(row, _w.Files);
        var result = await new GetAdminAssociationLegalQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId), default);

        Assert.Equal(row.VerificationId, result.Current!.Verification.VerificationId);
        Assert.True(Assert.Single(result.Checklist).Uploaded);
        Assert.False(result.CanPurchase);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task SentFilesListsOnlyReviewedFilesAndMarksRemovedOnes()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(Domain.Enums.AssociationVerificationStatus.NEED_MORE_INFO, Domain.Enums.AssociationVerificationKind.REVERIFICATION);
        row.SubmittedAt = TestData.Now.AddDays(-1);
        var removed = await _w.Store.SeedDocument(row, _w.Files, TestData.Now.AddDays(-2));
        removed.RemovedAt = TestData.Now.AddHours(-1);
        await _w.Store.SeedDocument(row, _w.Files, TestData.Now.AddHours(-1));

        var result = await new GetAdminAssociationLegalQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId), default);

        // The file added since the return has not been sent yet; the removed one was, and is marked.
        var sent = Assert.Single(result.SubmittedDocuments);
        Assert.Equal((removed.DocumentId, removed.RemovedAt), (sent.FileId, sent.RemovedAt));
    }
}
