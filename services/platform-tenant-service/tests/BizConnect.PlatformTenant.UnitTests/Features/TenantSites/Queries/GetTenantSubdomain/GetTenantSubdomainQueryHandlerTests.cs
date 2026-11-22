using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantSubdomain;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries.GetTenantSubdomain;

public sealed class GetTenantSubdomainQueryHandlerTests
{
    private readonly FakeTenantStore _store = new();

    private Task<TenantSubdomainView> Read(GetTenantSubdomainQuery request, CancellationToken ct = default) =>
        new GetTenantSubdomainQueryHandler(_store, _store).Handle(request, ct);

    [Fact]
    public async Task SuggestsWithoutAssigningPortal()
    {
        var result = await Read(new(TestData.TenantId));

        Assert.Equal("hbba", result.SuggestedSubdomain);
        Assert.Null(_store.Row!.Subdomain);
        Assert.Equal(0, _store.Saves);
    }
}
