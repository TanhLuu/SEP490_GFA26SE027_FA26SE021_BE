using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.SubmitTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands.SubmitTenantChangeRequest;

/// <summary>
/// Submit the current draft and reject stale submissions.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SubmitTenantChangeRequestCommandHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public SubmitTenantChangeRequestCommandHandlerTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Submit(TenantChangeRequest row, long? version = null) =>
        new SubmitTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, row.RequestId, new TenantChangeVersion(version ?? row.Version)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ChangesRequestWithCurrentVersion()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.AWAITING_TENANT);

        var result = await Submit(row);

        Assert.Equal((TenantChangeRequestStatus.SUBMITTED, 2L), (result.Request.Status, result.Request.Version));
        Assert.Equal(1, _w.Store.Saves);
    }


    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionThrowsConflict()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.AWAITING_TENANT);
        await Assert.ThrowsAsync<ConflictException>(() => Submit(row, row.Version - 1));
    }
}
