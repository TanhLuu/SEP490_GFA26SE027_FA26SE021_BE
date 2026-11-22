using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequests;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries.GetTenantChangeRequests;

public sealed class GetTenantChangeRequestsQueryHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();

    [Fact]
    public async Task ReturnsTenantChangeRequestsList()
    {
        var req = _w.Store.Seed();
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Granted.Add(TenantPermissions.ProfileRead);

        var handler = new GetTenantChangeRequestsQueryHandler(_w.Store, new TenantAccessPolicy(_w.Actor), _w.Actor);
        var res = await handler.Handle(new(TestData.TenantId), default);

        Assert.NotNull(res);
        Assert.Single(res);
    }

    [Fact]
    public async Task SuperAdminThrowsForbidden()
    {
        var req = _w.Store.Seed();
        _w.Actor.IsSuperAdmin = true;

        var handler = new GetTenantChangeRequestsQueryHandler(_w.Store, new TenantAccessPolicy(_w.Actor), _w.Actor);
        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(new(TestData.TenantId), default));
    }
}
