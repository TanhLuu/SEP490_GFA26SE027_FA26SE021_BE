using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSite;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries;

// FN-011-02 View the association public page
public sealed class GetTenantSiteTests
{
    private readonly FakeTenantStore _store = new();

    private Task<TenantSiteView> Read(GetTenantSiteQuery request, CancellationToken ct = default) =>
        new GetTenantSiteQueryHandler(_store, _store).Handle(request, ct);

    [Fact, UnitCase("FN-011-02", "UTCID03", "N", Pre = "ACTIVE association owns hbba", Input = "Mixed-case public label",
        Return = "Normalized public portal and defaults", Exception = "None")]
    public async Task FN011_02_UTCID03_ReturnsActivePortalWithDefaultSections()
    {
        _store.Row!.Subdomain = "hbba";

        var result = await Read(new(" HBBA "));

        Assert.Equal(TestData.TenantId, result.TenantId);
        Assert.Same(_store.LandingDefaults, result.Landing);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-011-02", "UTCID04", "A", Pre = "Valid stored state", Input = "Reserved label",
        Return = "Same not-found response; no lookup", Exception = "NotFoundException")]
    public async Task FN011_02_UTCID04_ReservedLabelDoesNotEnumerateTenants()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Read(new("admin")));
        Assert.Equal(0, _store.Reads);
    }
}
