using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CreateTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands;

// FN-014-02 Create, edit and submit a change request
public sealed class CreateTenantChangeRequestTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public CreateTenantChangeRequestTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Create(TenantChangeRequestInput? input = null) =>
        new CreateTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, input ?? new("Business name changed", DisplayName: "New association")), default);

    [Fact, UnitCase("FN-014-02", "UTCID01", "N", Pre = "Association profile verified", Input = "Propose display name 'New association'",
        Return = "Draft AWAITING_TENANT, version 1; current profile unchanged", Exception = "None")]
    public async Task FN014_02_UTCID01_CreatesDraftWithoutChangingVerifiedProfile()
    {
        var old = _w.Store.Profile.DisplayName;

        var result = await Create();

        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, 1L, "New association"), (result.Request.Status, result.Request.Version, result.Request.ProposedDisplayName));
        Assert.Equal(old, _w.Store.Profile.DisplayName);
        Assert.Single(_w.Store.Requests);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-02", "UTCID08", "A", Pre = "An open draft exists", Input = "Another draft",
        Return = "No duplicate", Exception = "ConflictException")]
    public async Task FN014_02_UTCID08_RefusesSecondOpenRequest()
    {
        _w.Store.Seed();

        await Assert.ThrowsAsync<ConflictException>(() => Create());
        Assert.Single(_w.Store.Requests);
        Assert.Equal(0, _w.Store.Saves);
    }
}
