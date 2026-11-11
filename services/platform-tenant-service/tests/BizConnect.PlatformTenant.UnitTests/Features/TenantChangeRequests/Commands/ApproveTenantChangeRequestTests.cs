using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.ApproveTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands;

// FN-014-04 Review or request additional information
public sealed class ApproveTenantChangeRequestTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public ApproveTenantChangeRequestTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Approve(TenantChangeRequest row, long? version = null) =>
        new ApproveTenantChangeRequestCommandHandler(_w.Store, _w.Actor, _w.Clock, Gate()).Handle(new(row.RequestId, new(version ?? row.Version, "Decision after document review")), default);

    [Fact, UnitCase("FN-014-04", "UTCID01", "N", Pre = "Change request SUBMITTED proposing 'New association'", Input = "SA approves",
        Return = "Request APPROVED by SA, version 2; display name changed; DISPLAY_NAME change linked to the request", Exception = "None")]
    public async Task FN014_04_UTCID01_RecordsAdministrativeDecision()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var result = await Approve(row);

        Assert.Equal((TenantChangeRequestStatus.APPROVED, TestData.AccountId, 2L), (result.Request.Status, result.Request.DecidedByAccountId, result.Request.Version));
        Assert.Equal(1, _w.Store.Saves);
        Assert.Equal("New association", _w.Store.Profile.DisplayName);
        Assert.Equal(("DISPLAY_NAME", row.RequestId), (Assert.Single(_w.Store.Changes).Field, _w.Store.Changes[0].RequestId));
    }

    [Fact, UnitCase("FN-014-04", "UTCID06", "A", Pre = "Caller is the association administrator", Input = "Approve the change request",
        Return = "Request stays SUBMITTED; nothing saved", Exception = "ForbiddenException")]
    public async Task FN014_04_UTCID06_TenantAdministratorCannotDecide()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        await Assert.ThrowsAsync<ForbiddenException>(() => Approve(row));
        Assert.Equal(TenantChangeRequestStatus.SUBMITTED, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }
}
