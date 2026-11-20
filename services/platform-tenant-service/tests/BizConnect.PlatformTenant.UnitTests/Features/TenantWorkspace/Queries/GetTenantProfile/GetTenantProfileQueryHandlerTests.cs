using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetTenantProfile;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantWorkspace.Queries.GetTenantProfile;

public sealed class GetTenantProfileQueryHandlerTests
{
    private readonly TenantWorkspaceWorld _w = new();

    [Fact]
    public async Task ReturnsTenantProfile()
    {
        var handler = new GetTenantProfileQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Gate());
        var res = await handler.Handle(new(TestData.TenantId), default);

        Assert.NotNull(res);
        Assert.NotNull(res.DisplayName);
    }
}
