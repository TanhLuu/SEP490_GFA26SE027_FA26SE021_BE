using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries.GetAssociationLegal;

public sealed class GetAssociationLegalQueryHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Fact]
    public async Task ReturnsDossierAndChecklist()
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
