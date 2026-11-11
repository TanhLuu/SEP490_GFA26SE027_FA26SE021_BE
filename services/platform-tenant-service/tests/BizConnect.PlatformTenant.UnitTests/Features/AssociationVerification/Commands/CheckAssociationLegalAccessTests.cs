using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CheckAssociationLegalAccess;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-012-04 Submit and track the association legal dossier
public sealed class CheckAssociationLegalAccessTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Fact, UnitCase("FN-012-04", "UTCID01", "N", Pre = "AA of the association with profile update permission", Input = "Check legal dossier access for editing",
        Return = "Access granted; nothing saved", Exception = "None")]
    public async Task FN012_04_UTCID01_AllowsOwnTenantProfileUpdate()
    {
        _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate);

        await new CheckAssociationLegalAccessCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, true), default);

        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-012-04", "UTCID08", "A", Pre = "Caller belongs to another association", Input = "Check legal dossier access",
        Return = "No access; no document read", Exception = "ForbiddenException")]
    public async Task FN012_04_UTCID08_RejectsCrossTenantAccess()
    {
        _w.Actor.Granted.Add(TenantPermissions.ProfileRead);
        _w.Actor.TenantId = Guid.NewGuid();

        await Assert.ThrowsAsync<ForbiddenException>(() => new CheckAssociationLegalAccessCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, false), default));
        Assert.Empty(_w.Files.Reads);
    }
}
