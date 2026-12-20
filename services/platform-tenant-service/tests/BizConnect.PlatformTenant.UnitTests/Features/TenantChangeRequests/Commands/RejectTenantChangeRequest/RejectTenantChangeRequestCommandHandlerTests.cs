using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RejectTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands.RejectTenantChangeRequest;

/// <summary>
/// Record the administrative rejection only for the current request version.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RejectTenantChangeRequestCommandHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public RejectTenantChangeRequestCommandHandlerTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Reject(TenantChangeRequest row, long? version = null) =>
        new RejectTenantChangeRequestCommandHandler(_w.Store, _w.Actor, _w.Clock, Gate()).Handle(new(row.RequestId, new(version ?? row.Version, "Decision after document review")), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RecordsAdministrativeDecision()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var result = await Reject(row);

        Assert.Equal((TenantChangeRequestStatus.REJECTED, TestData.AccountId, 2L), (result.Request.Status, result.Request.DecidedByAccountId, result.Request.Version));
        Assert.Equal(1, _w.Store.Saves);
        Assert.Empty(_w.Store.Changes);
    }


    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionThrowsConflict()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);
        await Assert.ThrowsAsync<ConflictException>(() =>
            new RejectTenantChangeRequestCommandHandler(_w.Store, _w.Actor, _w.Clock, Gate()).Handle(new(row.RequestId, new(row.Version - 1, "Reason")), default));
    }
}
