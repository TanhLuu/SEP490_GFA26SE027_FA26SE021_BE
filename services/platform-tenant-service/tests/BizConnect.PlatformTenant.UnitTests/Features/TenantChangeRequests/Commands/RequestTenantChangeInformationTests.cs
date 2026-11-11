using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RequestTenantChangeInformation;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands;

// FN-014-04 Review or request additional information
public sealed class RequestTenantChangeInformationTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public RequestTenantChangeInformationTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Request(TenantChangeRequest row, long? version = null) =>
        new RequestTenantChangeInformationCommandHandler(_w.Store, _w.Actor, _w.Clock, Gate()).Handle(new(row.RequestId, new(version ?? row.Version, "Decision after document review")), default);

    [Fact, UnitCase("FN-014-04", "UTCID03", "N", Pre = "Change request SUBMITTED", Input = "SA requests more information",
        Return = "Request back to AWAITING_TENANT, version 2; profile unchanged", Exception = "None")]
    public async Task FN014_04_UTCID03_RecordsAdministrativeDecision()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var result = await Request(row);

        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, TestData.AccountId, 2L), (result.Request.Status, result.Request.DecidedByAccountId, result.Request.Version));
        Assert.Equal(1, _w.Store.Saves);
        Assert.Empty(_w.Store.Changes);
    }
}
