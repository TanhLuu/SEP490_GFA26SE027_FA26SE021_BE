using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using Microsoft.Extensions.Logging.Abstractions;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.DeleteTenantBrandingImage;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantWorkspace.Commands.DeleteTenantBrandingImage;

public sealed class DeleteTenantBrandingImageCommandHandlerTests
{
    private readonly TenantWorkspaceWorld _w = new();

    private Task<TenantBrandingResponse> Delete() =>
        new DeleteTenantBrandingImageCommandHandler(_w.Access(), _w.Gate(), _w.Actor, _w.Files, _w.Clock, NullLogger<DeleteTenantBrandingImageCommandHandler>.Instance, _w.Actions()).Handle(new(TestData.TenantId, false, _w.Store.Row!.Branding!.UpdatedAt), default);

    [Fact]
    public async Task ClearsMetadataThenDeletesOldObject()
    {
        await TestData.SeedLogo(_w.Store.Row!, _w.Files);
        var key = _w.Store.Row!.Branding!.LogoObjectKey;

        var result = await Delete();

        Assert.Null(result.LogoObjectKey);
        Assert.Null(_w.Store.Row.Branding.LogoChecksum);
        Assert.Equal(key, Assert.Single(_w.Files.Deleted));
        Assert.Empty(_w.Files.Stored);
        Assert.Equal(1, _w.Store.Saves);
    }


    [Fact]
    public async Task StaleVersionThrowsConflict()
    {
        await TestData.SeedLogo(_w.Store.Row!, _w.Files);
        var handler = new DeleteTenantBrandingImageCommandHandler(
            _w.Access(), _w.Gate(), _w.Actor, _w.Files, _w.Clock,
            NullLogger<DeleteTenantBrandingImageCommandHandler>.Instance, _w.Actions());

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new(TestData.TenantId, false, TestData.Now.AddDays(-10)), default));
    }

}
