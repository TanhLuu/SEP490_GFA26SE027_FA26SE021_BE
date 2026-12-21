using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAvailablePlans;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries.GetAvailablePlans;

/// <summary>
/// Offer only plan versions that can currently be selected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetAvailablePlansQueryHandlerTests
{
    private readonly FakeCatalog _store = new();
    private readonly TestClock _clock = new();

    private Task<IReadOnlyList<PlatformPlanListItemResponse>> Read(GetAvailablePlansQuery request, CancellationToken ct = default) =>
        new GetAvailablePlansQueryHandler(_store, _clock).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task ListsOnlyCurrentlySelectableVersions()
    {
        var result = await Read(new());

        Assert.Equal(_store.Versions[0].PlanVersionId, Assert.Single(Assert.Single(result).Versions).PlanVersionId);
    }
}
