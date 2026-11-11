using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.UpdateTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands;

// FN-014-02 Create, edit and submit a change request
public sealed class UpdateTenantChangeRequestTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public UpdateTenantChangeRequestTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Update(TenantChangeRequest row, long? version = null) =>
        new UpdateTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, row.RequestId, new TenantChangeRequestUpdate(version ?? row.Version, "New trading identity", DisplayName: "Revised name")), default);

    [Fact, UnitCase("FN-014-02", "UTCID04", "N", Pre = "Draft change request at version 1", Input = "Edit with version 1",
        Return = "Draft updated, version 2", Exception = "None")]
    public async Task FN014_02_UTCID04_ChangesRequestWithCurrentVersion()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.AWAITING_TENANT);

        var result = await Update(row);

        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, 2L), (result.Request.Status, result.Request.Version));
        Assert.Equal(1, _w.Store.Saves);
    }
}
