using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetFeatures;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries;

// FN-015-03 Manage the feature and quota catalog
public sealed class GetFeaturesTests
{
    private readonly FakeCatalog _store = new();

    [Fact, UnitCase("FN-015-03", "UTCID06", "N", Pre = "Active feature definitions", Input = "Catalog list query",
        Return = "Mapped rows sorted by canonical code", Exception = "None")]
    public async Task FN015_03_UTCID06_ReturnsSortedCatalogRows()
    {
        var result = await new GetFeaturesQueryHandler(_store).Handle(new(CatalogStatus.ACTIVE), default);

        Assert.Equal(_store.Features.Select(r => r.Code).Order(), result.Select(r => r.Code));
        Assert.Equal(0, _store.Saves);
    }
}
