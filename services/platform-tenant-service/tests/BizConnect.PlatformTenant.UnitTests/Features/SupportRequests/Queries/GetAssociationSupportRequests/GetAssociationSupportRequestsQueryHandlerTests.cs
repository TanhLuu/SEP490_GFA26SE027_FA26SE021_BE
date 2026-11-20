using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportRequests;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetAssociationSupportRequests;

public sealed class GetAssociationSupportRequestsQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task ReturnsPagedRequestsForAssociationAdmin()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        _w.Actor.TenantId = TestData.TenantId;
        _w.Actor.Granted.Add(TenantPermissions.SupportRead);

        var handler = new GetAssociationSupportRequestsQueryHandler(_w.Store, _w.Access(), _w.Actor);
        var res = await handler.Handle(new(TestData.TenantId, 1, 10), default);

        Assert.NotNull(res);
    }

    [Fact]
    public async Task NonAssociationAdminThrowsForbidden()
    {
        _w.Actor.IsSuperAdmin = true;
        var handler = new GetAssociationSupportRequestsQueryHandler(_w.Store, _w.Access(), _w.Actor);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(TestData.TenantId, 1, 10), default));
    }
}
