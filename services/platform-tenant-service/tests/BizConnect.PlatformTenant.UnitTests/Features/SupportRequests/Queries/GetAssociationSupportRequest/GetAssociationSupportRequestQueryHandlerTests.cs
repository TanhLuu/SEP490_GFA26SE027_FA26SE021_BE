using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportRequest;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetAssociationSupportRequest;

public sealed class GetAssociationSupportRequestQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task ReturnsRequestForAssociationAdmin()
    {
        var req = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        req.RecipientTenantId = TestData.TenantId;
        _w.Store.Requests.Add(req);

        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        _w.Actor.TenantId = TestData.TenantId;
        _w.Actor.Granted.Add(TenantPermissions.SupportRead);

        var handler = new GetAssociationSupportRequestQueryHandler(_w.Store, _w.Access(), _w.Actor);
        var res = await handler.Handle(new(TestData.TenantId, req.SupportRequestId), default);

        Assert.NotNull(res);
        Assert.Equal(req.SupportRequestId, res.SupportRequestId);
    }

    [Fact]
    public async Task NonAssociationAdminThrowsForbidden()
    {
        _w.Actor.IsSuperAdmin = true;
        var handler = new GetAssociationSupportRequestQueryHandler(_w.Store, _w.Access(), _w.Actor);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(TestData.TenantId, Guid.NewGuid()), default));
    }
}
