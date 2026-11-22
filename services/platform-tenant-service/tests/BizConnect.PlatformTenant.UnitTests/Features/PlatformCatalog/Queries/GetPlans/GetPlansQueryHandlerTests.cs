using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetPlans;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries.GetPlans;

public sealed class GetPlansQueryHandlerTests
{
    private readonly FakeCatalog _store = new();

    [Fact]
    public async Task ReturnsSortedCatalogRows()
    {
        var result = await new GetPlansQueryHandler(_store).Handle(new(CatalogStatus.ACTIVE), default);

        Assert.Equal(_store.Plans.Select(r => r.Code).Order(), result.Select(r => r.Code));
        Assert.Equal(0, _store.Saves);
    }
}
