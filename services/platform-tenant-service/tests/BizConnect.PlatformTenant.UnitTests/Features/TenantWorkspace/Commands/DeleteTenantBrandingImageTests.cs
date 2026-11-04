using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using Microsoft.Extensions.Logging.Abstractions;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.DeleteTenantBrandingImage;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantWorkspace.Commands;

// FN-014-01 Update permitted information and branding
public sealed class DeleteTenantBrandingImageTests
{
    private readonly TenantWorkspaceWorld _w = new();

    private Task<TenantBrandingResponse> Delete() =>
        new DeleteTenantBrandingImageCommandHandler(_w.Access(), _w.Gate(), _w.Actor, _w.Files, _w.Clock, NullLogger<DeleteTenantBrandingImageCommandHandler>.Instance, _w.Actions()).Handle(new(TestData.TenantId, false, _w.Store.Row!.Branding!.UpdatedAt), default);

    [Fact, UnitCase("FN-014-01", "UTCID07", "N", Pre = "Logo exists", Input = "Delete with current version",
        Return = "Metadata cleared, old object deleted", Exception = "None")]
    public async Task FN014_01_UTCID07_ClearsMetadataThenDeletesOldObject()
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
}
