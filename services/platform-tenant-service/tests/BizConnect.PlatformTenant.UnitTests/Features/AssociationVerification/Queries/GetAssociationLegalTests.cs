using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries;

// FN-012-04 Submit and track the association legal dossier
public sealed class GetAssociationLegalTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Fact, UnitCase("FN-012-04", "UTCID10", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN012_04_UTCID10_ReturnsDossierAndChecklist()
    {
        var row = _w.Store.Seed();

        await _w.Store.SeedDocument(row, _w.Files);
        var result = await new GetAssociationLegalQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId), default);

        Assert.Equal(row.VerificationId, result.Current!.Verification.VerificationId);
        Assert.True(Assert.Single(result.Checklist).Uploaded);
        Assert.False(result.CanPurchase);
        Assert.Equal(0, _w.Store.Saves);
    }
}
