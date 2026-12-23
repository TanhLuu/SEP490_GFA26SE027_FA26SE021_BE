using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Commands.SetPackageActive;

/// <summary>
/// Only the owning association may activate or deactivate a package; the current offer version stays unchanged.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SetPackageActiveCommandHandlerTests
{
    private readonly MembershipCatalogWorld _w = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task DeactivatesCatalogWithoutChangingOffer()
    {
        var package = TestData.Package(_w.Store);
        var version = package.CurrentVersionId;

        var result = await new SetPackageActiveCommandHandler(_w.Actions(), _w.Store, _w.Clock, _w.Billing).Handle(new(TestData.TenantId, package.PackageId, false), default);

        Assert.Equal((ActiveStatus.INACTIVE, version), (result.Status, result.CurrentVersionId));
        Assert.Single(_w.Store.Rows<MembershipPackageVersion>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OtherAssociationCannotDeactivatePackage()
    {
        var package = TestData.Package(_w.Store);
        _w.Actor.Tenant = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => new SetPackageActiveCommandHandler(_w.Actions(), _w.Store, _w.Clock, _w.Billing).Handle(new(TestData.TenantId, package.PackageId, false), default));

        Assert.Equal(403, error.Status);
        Assert.Equal(ActiveStatus.ACTIVE, _w.Store.Rows<MembershipPackage>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }
}
