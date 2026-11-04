using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSubdomain;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries;

// FN-014-01 Update permitted information and branding
public sealed class GetTenantSubdomainTests
{
    private readonly FakeTenantStore _store = new();

    private Task<TenantSubdomainView> Read(GetTenantSubdomainQuery request, CancellationToken ct = default) =>
        new GetTenantSubdomainQueryHandler(_store, _store).Handle(request, ct);

    [Fact, UnitCase("FN-014-01", "UTCID05", "N", Pre = "ACTIVE tenant has no subdomain", Input = "Tenant subdomain query",
        Return = "Available suggestion; no mutation", Exception = "None")]
    public async Task FN014_01_UTCID05_SuggestsWithoutAssigningPortal()
    {
        var result = await Read(new(TestData.TenantId));

        Assert.Equal("hbba", result.SuggestedSubdomain);
        Assert.Null(_store.Row!.Subdomain);
        Assert.Equal(0, _store.Saves);
    }
}
