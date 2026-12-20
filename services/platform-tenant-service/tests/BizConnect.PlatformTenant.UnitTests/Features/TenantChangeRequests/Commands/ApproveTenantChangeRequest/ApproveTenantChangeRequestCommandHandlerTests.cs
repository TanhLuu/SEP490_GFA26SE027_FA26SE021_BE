using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.ApproveTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands.ApproveTenantChangeRequest;

/// <summary>
/// Recheck tax ID availability at approval and reject stale or unauthorized decisions.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ApproveTenantChangeRequestCommandHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public ApproveTenantChangeRequestCommandHandlerTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Approve(TenantChangeRequest row, long? version = null) =>
        new ApproveTenantChangeRequestCommandHandler(_w.Store, _w.Actor, _w.Clock, Gate()).Handle(new(row.RequestId, new(version ?? row.Version, "Decision after document review")), default);

    [Fact]
    public async Task RecordsAdministrativeDecision()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var result = await Approve(row);

        Assert.Equal((TenantChangeRequestStatus.APPROVED, TestData.AccountId, 2L), (result.Request.Status, result.Request.DecidedByAccountId, result.Request.Version));
        Assert.Equal(1, _w.Store.Saves);
        Assert.Equal("New association", _w.Store.Profile.DisplayName);
        Assert.Equal(("DISPLAY_NAME", row.RequestId), (Assert.Single(_w.Store.Changes).Field, _w.Store.Changes[0].RequestId));
        var notice = Assert.Single(_w.Store.Outbox);
        Assert.Equal((TenantChangeNotice.EventType, row.RequestId), (notice.EventType, notice.AggregateId));
        Assert.Contains("\"status\":\"APPROVED\"", notice.Payload);
    }

    [Fact]
    public async Task TenantAdministratorCannotDecide()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        await Assert.ThrowsAsync<ForbiddenException>(() => Approve(row));
        Assert.Equal(TenantChangeRequestStatus.SUBMITTED, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }


    [Fact]
    public async Task StaleVersionThrowsConflict()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);
        await Assert.ThrowsAsync<ConflictException>(() => Approve(row, row.Version - 1));
        Assert.Empty(_w.Store.Outbox);
    }

    [Fact]
    public async Task ApprovedTaxIdReplacesTheCurrentOneAndIsRecorded()
    {
        _w.Actor.IsSuperAdmin = true;
        _w.Store.Tenant.TaxId = "0123456789"; // collected before the check digit was verified
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);
        row.ProposedDisplayName = null;
        row.ProposedTaxId = "0101248141";

        await Approve(row);

        Assert.Equal("0101248141", _w.Store.Tenant.TaxId);
        var change = Assert.Single(_w.Store.Changes);
        Assert.Equal(("TAX_ID", "0123456789", "0101248141"), (change.Field, change.OldValue, change.NewValue));
    }

    [Fact]
    public async Task TaxIdTakenSinceSubmissionIsNotApproved()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);
        row.ProposedTaxId = "0101248141";
        _w.Store.TakenTaxIds.Add("0101248141");

        await Assert.ThrowsAsync<ConflictException>(() => Approve(row));

        Assert.Equal(TenantChangeRequestStatus.SUBMITTED, row.Status);
        Assert.Null(_w.Store.Tenant.TaxId);
        Assert.Equal(0, _w.Store.Saves);
    }

}
