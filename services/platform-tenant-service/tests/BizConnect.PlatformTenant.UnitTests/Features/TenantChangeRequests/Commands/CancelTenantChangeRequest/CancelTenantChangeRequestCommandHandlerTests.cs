using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CancelTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands.CancelTenantChangeRequest;

/// <summary>
/// Only a current version of an open change request may be cancelled.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CancelTenantChangeRequestCommandHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public CancelTenantChangeRequestCommandHandlerTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Cancel(TenantChangeRequest row, long? version = null) =>
        new CancelTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, row.RequestId, new TenantChangeVersion(version ?? row.Version)), default);

    [Fact]
    public async Task ChangesRequestWithCurrentVersion()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.AWAITING_TENANT);

        var result = await Cancel(row);

        Assert.Equal((TenantChangeRequestStatus.CANCELLED, 2L), (result.Request.Status, result.Request.Version));
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task RejectsStaleVersion()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.AWAITING_TENANT);

        await Assert.ThrowsAsync<ConflictException>(() => Cancel(row, 0));
        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, 1L, 0), (row.Status, row.Version, _w.Store.Saves));
    }

    [Fact]
    public async Task TerminalRequestCannotChange()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.APPROVED);

        await Assert.ThrowsAsync<ConflictException>(() => Cancel(row));
        Assert.Equal(TenantChangeRequestStatus.APPROVED, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }
}
