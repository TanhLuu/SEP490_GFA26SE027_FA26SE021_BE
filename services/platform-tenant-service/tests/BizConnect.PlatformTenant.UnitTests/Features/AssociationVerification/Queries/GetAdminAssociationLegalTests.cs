using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAdminAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries;

// FN-012-05 Review the association legal dossier
public sealed class GetAdminAssociationLegalTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Fact, UnitCase("FN-012-05", "UTCID06", "N", Pre = "Dossier with one uploaded document", Input = "SA opens the dossier",
        Return = "Dossier and checklist (uploaded) returned; nothing saved", Exception = "None")]
    public async Task FN012_05_UTCID06_ReturnsDossierAndChecklist()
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
}
