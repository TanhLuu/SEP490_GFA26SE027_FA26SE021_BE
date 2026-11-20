using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetFeatures;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries.GetFeatures;

public sealed class GetFeaturesQueryHandlerTests
{
    private readonly FakeCatalog _store = new();

    [Fact]
    public async Task ReturnsSortedCatalogRows()
    {
        var result = await new GetFeaturesQueryHandler(_store).Handle(new(CatalogStatus.ACTIVE), default);

        Assert.Equal(_store.Features.Select(r => r.Code).Order(), result.Select(r => r.Code));
        Assert.Equal(0, _store.Saves);
    }
}
