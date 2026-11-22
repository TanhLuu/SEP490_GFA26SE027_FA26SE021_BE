using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetPublicTenantBrandingImage;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantWorkspace.Queries.GetPublicTenantBrandingImage;

public sealed class GetPublicTenantBrandingImageQueryHandlerTests
{
    private readonly TenantWorkspaceWorld _w = new();

    [Fact]
    public async Task ReturnsSeededLogoImage()
    {
        await TestData.SeedLogo(_w.Store.Row!, _w.Files);
        _w.Store.Row!.Subdomain = "hbba";

        var handler = new GetPublicTenantBrandingImageQueryHandler(_w.Store, _w.Files);
        var res = await handler.Handle(new("hbba", false), default);

        Assert.NotNull(res);
        Assert.Equal("image/jpeg", res.ContentType);
    }

    [Fact]
    public async Task NotFoundThrows()
    {
        var handler = new GetPublicTenantBrandingImageQueryHandler(_w.Store, _w.Files);
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new("unknown", false), default));
    }
}
