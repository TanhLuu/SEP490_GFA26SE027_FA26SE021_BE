using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetTenantBrandingImage;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantWorkspace.Queries.GetTenantBrandingImage;

public sealed class GetTenantBrandingImageQueryHandlerTests
{
    private readonly TenantWorkspaceWorld _w = new();

    [Fact]
    public async Task ReturnsSeededBrandingImage()
    {
        await TestData.SeedLogo(_w.Store.Row!, _w.Files);

        var handler = new GetTenantBrandingImageQueryHandler(_w.Store, _w.Access(), _w.Files);
        var res = await handler.Handle(new(TestData.TenantId, false), default);

        Assert.NotNull(res);
        Assert.Equal("image/jpeg", res.ContentType);
    }

    [Fact]
    public async Task WithoutImageThrowsNotFound()
    {
        var handler = new GetTenantBrandingImageQueryHandler(_w.Store, _w.Access(), _w.Files);
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new(TestData.TenantId, false), default));
    }
}
