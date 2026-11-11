using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSite;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries;

// FN-011-02 View association public page content
public sealed class GetTenantSiteTests
{
    private readonly FakeTenantStore _store = new();

    private Task<TenantSiteView> Read(GetTenantSiteQuery request, CancellationToken ct = default) =>
        new GetTenantSiteQueryHandler(_store, _store).Handle(request, ct);

    [Fact, UnitCase("FN-011-02", "UTCID03", "A", Pre = "'admin' is a reserved subdomain", Input = "Reserved label",
        Return = "Same not-found response; no lookup", Exception = "NotFoundException")]
    public async Task FN011_02_UTCID03_ReservedLabelDoesNotEnumerateTenants()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Read(new("admin")));
        Assert.Equal(0, _store.Reads);
    }
}
