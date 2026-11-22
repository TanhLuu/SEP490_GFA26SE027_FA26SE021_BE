using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequest;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries.GetTenantChangeRequest;

public sealed class GetTenantChangeRequestQueryHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();

    [Fact]
    public async Task AssociationUserReturnsTenantChangeRequest()
    {
        var req = _w.Store.Seed();
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.TenantId = req.TenantId;
        _w.Actor.Granted.Add(TenantPermissions.ProfileRead);

        var handler = new GetTenantChangeRequestQueryHandler(_w.Store, new TenantAccessPolicy(_w.Actor), _w.Actor);
        var res = await handler.Handle(new(req.TenantId, req.RequestId), default);

        Assert.NotNull(res);
        Assert.Equal(req.RequestId, res.Request.RequestId);
    }

    [Fact]
    public async Task PlatformAdminReturnsTenantChangeRequest()
    {
        var req = _w.Store.Seed();
        _w.Actor.IsSuperAdmin = true;

        var handler = new GetTenantChangeRequestQueryHandler(_w.Store, new TenantAccessPolicy(_w.Actor), _w.Actor);
        var res = await handler.Handle(new(null, req.RequestId), default);

        Assert.NotNull(res);
        Assert.Equal(req.RequestId, res.Request.RequestId);
    }

    [Fact]
    public async Task NotFoundThrows()
    {
        _w.Actor.IsSuperAdmin = true;
        var handler = new GetTenantChangeRequestQueryHandler(_w.Store, new TenantAccessPolicy(_w.Actor), _w.Actor);
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new(null, Guid.NewGuid()), default));
    }
}
