using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Commands;

// FN-027-02 Activate or deactivate a membership package
public sealed class SetPackageActiveTests
{
    private readonly MembershipCatalogWorld _w = new();

    [Fact, UnitCase("FN-027-02", "UTCID01", "N", Pre = "Active package", Input = "Deactivate it",
        Return = "Package INACTIVE; current version unchanged", Exception = "None")]
    public async Task FN027_02_UTCID01_DeactivatesCatalogWithoutChangingOffer()
    {
        var package = TestData.Package(_w.Store);
        var version = package.CurrentVersionId;

        var result = await new SetPackageActiveCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, package.PackageId, false), default);

        Assert.Equal((ActiveStatus.INACTIVE, version), (result.Status, result.CurrentVersionId));
        Assert.Single(_w.Store.Rows<MembershipPackageVersion>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-027-02", "UTCID02", "A", Pre = "Caller administers another association", Input = "Deactivate this package",
        Return = "Package stays ACTIVE", Exception = "BusinessException 403")]
    public async Task FN027_02_UTCID02_OtherAssociationCannotDeactivatePackage()
    {
        var package = TestData.Package(_w.Store);
        _w.Actor.Tenant = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => new SetPackageActiveCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, package.PackageId, false), default));

        Assert.Equal(403, error.Status);
        Assert.Equal(ActiveStatus.ACTIVE, _w.Store.Rows<MembershipPackage>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }
}
