using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CheckAssociationLegalAccess;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.CheckAssociationLegalAccess;

/// <summary>
/// Allow profile changes for the assigned administrator only. Staff permissions alone do not grant legal
/// access.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CheckAssociationLegalAccessCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task AllowsOwnTenantProfileUpdate()
    {
        _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate);

        await new CheckAssociationLegalAccessCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, true), default);

        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsStaffEvenWithTheProfilePermissions()
    {
        _w.Actor.Roles = [];
        _w.Actor.Granted.Add(TenantPermissions.ProfileRead);
        _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate);

        await Assert.ThrowsAsync<ForbiddenException>(() => new CheckAssociationLegalAccessCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, false), default));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsCrossTenantAccess()
    {
        _w.Actor.Granted.Add(TenantPermissions.ProfileRead);
        _w.Actor.TenantId = Guid.NewGuid();

        await Assert.ThrowsAsync<ForbiddenException>(() => new CheckAssociationLegalAccessCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, false), default));
        Assert.Empty(_w.Files.Reads);
    }
}
