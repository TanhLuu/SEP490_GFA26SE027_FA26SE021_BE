using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateTenantBranding;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantWorkspace.Commands;

// FN-014-01 Update permitted information and branding
public sealed class UpdateTenantBrandingTests
{
    private readonly TenantWorkspaceWorld _w = new();

    private Task<TenantBrandingResponse> Update(string primary = "#123456") =>
        new UpdateTenantBrandingCommandHandler(_w.Access(), _w.Clock, _w.Gate(), _w.Actor, _w.Actions()).Handle(new(TestData.TenantId, new("forged-key", null, primary, "#BC8B42", _w.Store.Row!.Branding?.UpdatedAt ?? DateTimeOffset.MinValue)), default);

    [Fact, UnitCase("FN-014-01", "UTCID05", "B", Pre = "Valid stored state", Input = "Non-hexadecimal primary color",
        Return = "No write", Exception = "ApplicationValidationException")]
    public async Task FN014_01_UTCID05_RejectsInvalidColorBeforeSaving()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Update("#GGGGGG"));
        Assert.Equal(0, _w.Store.Saves);
        Assert.Empty(_w.Store.Added);
    }
}
