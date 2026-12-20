using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSite;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries.GetTenantSite;

/// <summary>
/// Reserved subdomains must not disclose whether an association exists.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetTenantSiteQueryHandlerTests
{
    private readonly FakeTenantStore _store = new();

    private Task<TenantSiteView> Read(GetTenantSiteQuery request, CancellationToken ct = default) =>
        new GetTenantSiteQueryHandler(_store, _store).Handle(request, ct);

    [Fact]
    public async Task ReservedLabelDoesNotEnumerateTenants()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Read(new("admin")));
        Assert.Equal(0, _store.Reads);
    }
}
