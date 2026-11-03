using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RecallTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands;

// FN-014-03 Withdraw or cancel a valid request
public sealed class RecallTenantChangeRequestTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public RecallTenantChangeRequestTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Execute(TenantChangeRequest row, long? version = null) =>
        new RecallTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, row.RequestId, new TenantChangeVersion(version ?? row.Version)), default);

    [Fact, UnitCase("FN-014-03", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN014_03_UTCID04_ChangesRequestWithCurrentVersion()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var result = await Execute(row);

        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, 2L), (result.Request.Status, result.Request.Version));
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-03", "UTCID05", "A", Pre = "Valid stored state", Input = "Old request version",
        Return = "No state change", Exception = "ConflictException")]
    public async Task FN014_03_UTCID05_RejectsStaleVersion()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        await Assert.ThrowsAsync<ConflictException>(() => Execute(row, 0));
        Assert.Equal((TenantChangeRequestStatus.SUBMITTED, 1L, 0), (row.Status, row.Version, _w.Store.Saves));
    }

    [Fact, UnitCase("FN-014-03", "UTCID06", "A", Pre = "Request already approved", Input = "Valid request",
        Return = "No transition", Exception = "ConflictException")]
    public async Task FN014_03_UTCID06_TerminalRequestCannotChange()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.APPROVED);

        await Assert.ThrowsAsync<ConflictException>(() => Execute(row));
        Assert.Equal(TenantChangeRequestStatus.APPROVED, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }
}
