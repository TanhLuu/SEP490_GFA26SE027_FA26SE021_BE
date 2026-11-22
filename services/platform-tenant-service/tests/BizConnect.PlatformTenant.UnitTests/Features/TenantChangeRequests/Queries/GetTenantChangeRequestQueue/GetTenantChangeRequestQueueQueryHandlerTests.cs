using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequestQueue;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries.GetTenantChangeRequestQueue;

public sealed class GetTenantChangeRequestQueueQueryHandlerTests
{
    private readonly FakeChangeRequests _store = new();
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };
    private TenantAccessPolicy Access() => new(_actor);
    public GetTenantChangeRequestQueueQueryHandlerTests() { _actor.Granted.Add(TenantPermissions.ProfileUpdate); _actor.Granted.Add(TenantPermissions.ProfileRead); }

    [Fact]
    public async Task RejectsUnknownStatus()
    {
        _actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => new GetTenantChangeRequestQueueQueryHandler(_store, Access(), _actor).Handle(new(null, "submitted"), default));
    }


    [Fact]
    public async Task PlatformAdminReturnsQueue()
    {
        _actor.IsSuperAdmin = true;
        var handler = new GetTenantChangeRequestQueueQueryHandler(_store, Access(), _actor);
        var res = await handler.Handle(new(null, "SUBMITTED"), default);
        Assert.NotNull(res);
    }

}
