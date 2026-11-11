using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAvailablePlans;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries;

// FN-015-01 Create and update platform packages
public sealed class GetAvailablePlansTests
{
    private readonly FakeCatalog _store = new();
    private readonly TestClock _clock = new();

    private Task<IReadOnlyList<PlatformPlanListItemResponse>> Read(GetAvailablePlansQuery request, CancellationToken ct = default) =>
        new GetAvailablePlansQueryHandler(_store, _clock).Handle(request, ct);

    [Fact, UnitCase("FN-015-01", "UTCID05", "N", Pre = "Active plan with an effective version", Input = "Public plan list",
        Return = "Active plan and effective version", Exception = "None")]
    public async Task FN015_01_UTCID05_ListsOnlyCurrentlySelectableVersions()
    {
        var result = await Read(new());

        Assert.Equal(_store.Versions[0].PlanVersionId, Assert.Single(Assert.Single(result).Versions).PlanVersionId);
    }
}
