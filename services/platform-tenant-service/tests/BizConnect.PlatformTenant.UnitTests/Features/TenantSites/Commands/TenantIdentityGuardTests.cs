using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SetTenantSubdomain;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateTenantBranding;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateTenantProfile;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Commands;

// FN-014-01 Update permitted information and branding
public sealed class TenantIdentityGuardTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestClock _clock = new();
    private readonly TenantWorkspaceWorld _w = new();

    private Task<TenantSubdomainView> Subdomain(string? label, long? version = null) =>
        new SetTenantSubdomainCommandHandler(_store, _store, _clock, _store).Handle(new(TestData.TenantId, new(label, version ?? _store.Row!.Version)), default);
    private Task<TenantBrandingResponse> Colors(DateTimeOffset expected) =>
        new UpdateTenantBrandingCommandHandler(_w.Access(), _w.Clock, _w.Gate(), _w.Actor, _w.Actions()).Handle(new(TestData.TenantId, new("#123456", "#BC8B42", expected)), default);
    private Task<TenantProfileResponse> Description() =>
        new UpdateTenantProfileCommandHandler(_w.Access(), _w.Clock, _w.Gate(), _w.Actor, _w.Actions()).Handle(new(TestData.TenantId, new("Business network", TestData.Now)), default);

    [Fact, UnitCase("FN-014-01", "UTCID09", "N", Pre = "ACTIVE association has subdomain hbba", Input = "Blank subdomain",
        Return = "Portal label cleared; version advanced", Exception = "None")]
    public async Task FN014_01_UTCID09_BlankSubdomainClearsPortal()
    {
        await Subdomain("hbba");

        var result = await Subdomain("   ");

        Assert.Null(result.Subdomain);
        Assert.Null(_store.Row!.Subdomain);
    }

    [Fact, UnitCase("FN-014-01", "UTCID12", "A", Pre = "Label hbba is used by another association", Input = "Subdomain hbba",
        Return = "Subdomain not saved", Exception = "ConflictException (subdomain already used)")]
    public async Task FN014_01_UTCID12_TakenSubdomainIsRejected()
    {
        _store.Taken.Add("hbba");

        await Assert.ThrowsAsync<ConflictException>(() => Subdomain("hbba"));
        Assert.Null(_store.Row!.Subdomain);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-014-01", "UTCID13", "A", Pre = "Reserved labels: admin, www", Input = "Subdomain ADMIN",
        Return = "Subdomain not saved", Exception = "ApplicationValidationException (reserved for the system)")]
    public async Task FN014_01_UTCID13_ReservedSubdomainIsRejected()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Subdomain("ADMIN"));
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-014-01", "UTCID14", "A", Pre = "Association is SUSPENDED", Input = "Subdomain hbba",
        Return = "Subdomain not saved", Exception = "ConflictException (only after activation and while active)")]
    public async Task FN014_01_UTCID14_SuspendedAssociationCannotChangeSubdomain()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

        await Assert.ThrowsAsync<ConflictException>(() => Subdomain("hbba"));
        Assert.Null(_store.Row.Subdomain);
    }

    [Fact, UnitCase("FN-014-01", "UTCID15", "A", Pre = "Association at version N", Input = "Subdomain hbba with version N-1",
        Return = "Subdomain not saved", Exception = "ConflictException (reload and retry)")]
    public async Task FN014_01_UTCID15_StaleTenantVersionIsRejected()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Subdomain("hbba", _store.Row!.Version - 1));
        Assert.Null(_store.Row!.Subdomain);
    }

    [Fact, UnitCase("FN-014-01", "UTCID16", "A", Pre = "Staff of another association with BRANDING_UPDATE", Input = "Change colors of this association",
        Return = "No write", Exception = "ForbiddenException (tenant isolation)")]
    public async Task FN014_01_UTCID16_OtherAssociationCannotChangeColors()
    {
        _w.Deny(TenantPermissions.BrandingUpdate);

        await Assert.ThrowsAsync<ForbiddenException>(() => Colors(DateTimeOffset.MinValue));
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-01", "UTCID17", "A", Pre = "Branding saved at T1", Input = "Colors with an older ExpectedUpdatedAt",
        Return = "No write", Exception = "ConflictException (branding changed; reload)")]
    public async Task FN014_01_UTCID17_StaleBrandingIsRejected()
    {
        await TestData.SeedLogo(_w.Store.Row!, _w.Files);
        var saves = _w.Store.Saves;

        await Assert.ThrowsAsync<ConflictException>(() => Colors(_w.Store.Row!.Branding!.UpdatedAt.AddMinutes(-1)));
        Assert.Equal(saves, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-01", "UTCID18", "A", Pre = "Staff of another association with PROFILE_UPDATE", Input = "Change the description",
        Return = "No write", Exception = "ForbiddenException (tenant isolation)")]
    public async Task FN014_01_UTCID18_OtherAssociationCannotChangeDescription()
    {
        _w.Deny(TenantPermissions.ProfileUpdate);

        await Assert.ThrowsAsync<ForbiddenException>(() => Description());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-01", "UTCID20", "B", Pre = "Subdomain must be 3–63 characters", Input = "Subdomain 'ab' then 'abc'",
        Return = "'ab' rejected; 'abc' saved", Exception = "ApplicationValidationException for 'ab'")]
    public async Task FN014_01_UTCID20_SubdomainLengthLowerBoundary()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Subdomain("ab"));

        var result = await Subdomain("abc");

        Assert.Equal("abc", result.Subdomain);
    }
}
