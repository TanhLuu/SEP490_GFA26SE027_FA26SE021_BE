using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CreateTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands.CreateTenantChangeRequest;

public sealed class CreateTenantChangeRequestCommandHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public CreateTenantChangeRequestCommandHandlerTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Create(TenantChangeRequestInput? input = null) =>
        new CreateTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, input ?? new("Business name changed", DisplayName: "New association")), default);

    [Fact]
    public async Task CreatesDraftWithoutChangingVerifiedProfile()
    {
        var old = _w.Store.Profile.DisplayName;

        var result = await Create();

        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, 1L, "New association"), (result.Request.Status, result.Request.Version, result.Request.ProposedDisplayName));
        Assert.Equal(old, _w.Store.Profile.DisplayName);
        Assert.Single(_w.Store.Requests);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task RefusesSecondOpenRequest()
    {
        _w.Store.Seed();

        await Assert.ThrowsAsync<ConflictException>(() => Create());
        Assert.Single(_w.Store.Requests);
        Assert.Equal(0, _w.Store.Saves);
    }
}
