using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetTenantBranding;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantWorkspace.Queries.GetTenantBranding;

public sealed class GetTenantBrandingQueryHandlerTests
{
    private readonly TenantWorkspaceWorld _w = new();

    [Fact]
    public async Task ReturnsTenantBranding()
    {
        var handler = new GetTenantBrandingQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Gate());
        var res = await handler.Handle(new(TestData.TenantId), default);

        Assert.NotNull(res);
    }
}
