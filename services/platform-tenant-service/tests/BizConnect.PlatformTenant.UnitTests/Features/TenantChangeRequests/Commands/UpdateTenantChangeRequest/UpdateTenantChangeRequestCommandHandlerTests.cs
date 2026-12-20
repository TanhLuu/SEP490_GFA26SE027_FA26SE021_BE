using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.UpdateTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands.UpdateTenantChangeRequest;

/// <summary>
/// Check the current version before applying edits to the proposed profile.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateTenantChangeRequestCommandHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public UpdateTenantChangeRequestCommandHandlerTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Update(TenantChangeRequest row, long? version = null) =>
        new UpdateTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, row.RequestId, new TenantChangeRequestUpdate(version ?? row.Version, "New trading identity", DisplayName: "Revised name")), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ChangesRequestWithCurrentVersion()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.AWAITING_TENANT);

        var result = await Update(row);

        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, 2L), (result.Request.Status, result.Request.Version));
        Assert.Equal(1, _w.Store.Saves);
    }


    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionThrowsConflict()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.AWAITING_TENANT);
        await Assert.ThrowsAsync<ConflictException>(() => Update(row, row.Version - 1));
    }
}
