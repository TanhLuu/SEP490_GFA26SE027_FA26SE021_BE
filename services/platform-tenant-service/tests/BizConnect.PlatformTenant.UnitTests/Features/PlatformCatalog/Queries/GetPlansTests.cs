using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetPlans;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries;

// FN-015-01 Create and update platform plans
public sealed class GetPlansTests
{
    private readonly FakeCatalog _store = new();

    [Fact, UnitCase("FN-015-01", "UTCID08", "N", Pre = "Valid stored state", Input = "Catalog list query",
        Return = "Mapped rows sorted by canonical code", Exception = "None")]
    public async Task FN015_01_UTCID08_ReturnsSortedCatalogRows()
    {
        var result = await new GetPlansQueryHandler(_store).Handle(new(CatalogStatus.ACTIVE), default);

        Assert.Equal(_store.Plans.Select(r => r.Code).Order(), result.Select(r => r.Code));
        Assert.Equal(0, _store.Saves);
    }
}
