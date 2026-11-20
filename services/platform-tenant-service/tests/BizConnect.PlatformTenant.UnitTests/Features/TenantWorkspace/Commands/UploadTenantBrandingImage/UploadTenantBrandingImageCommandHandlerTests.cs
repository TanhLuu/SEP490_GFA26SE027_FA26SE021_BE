using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UploadTenantBrandingImage;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.UnitTests.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantWorkspace.Commands.UploadTenantBrandingImage;

public sealed class UploadTenantBrandingImageCommandHandlerTests
{
    private readonly TenantWorkspaceWorld _w = new();

    public UploadTenantBrandingImageCommandHandlerTests()
    {
        _w.Actor.Granted.Add(TenantPermissions.BrandingUpdate);
        _w.Store.Row!.Branding = new TenantBranding { TenantId = TestData.TenantId, UpdatedAt = TestData.Now };
    }

    [Fact]
    public async Task UploadsValidLogoImage()
    {
        var handler = new UploadTenantBrandingImageCommandHandler(
            _w.Store, _w.Access(), _w.Gate(), _w.Actor, _w.Files, _w.Clock,
            NullLogger<UploadTenantBrandingImageCommandHandler>.Instance, _w.Actions());

        var res = await handler.Handle(new(TestData.TenantId, false, TestData.Jpeg, _w.Store.Row!.Branding!.UpdatedAt), default);

        Assert.NotNull(res);
        Assert.NotNull(res.LogoObjectKey);
    }

    [Fact]
    public async Task MissingExpectedUpdatedAtThrows()
    {
        var handler = new UploadTenantBrandingImageCommandHandler(
            _w.Store, _w.Access(), _w.Gate(), _w.Actor, _w.Files, _w.Clock,
            NullLogger<UploadTenantBrandingImageCommandHandler>.Instance, _w.Actions());

        await Assert.ThrowsAsync<ApplicationValidationException>(
            () => handler.Handle(new(TestData.TenantId, false, TestData.Jpeg, null), default));
    }


    [Fact]
    public async Task MissingAuthenticationThrowsForbidden()
    {
        _w.Actor.AccountId = null;
        var handler = new UploadTenantBrandingImageCommandHandler(
            _w.Store, _w.Access(), _w.Gate(), _w.Actor, _w.Files, _w.Clock,
            NullLogger<UploadTenantBrandingImageCommandHandler>.Instance, _w.Actions());

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(TestData.TenantId, false, TestData.Jpeg, _w.Store.Row!.Branding!.UpdatedAt), default));
    }

}
