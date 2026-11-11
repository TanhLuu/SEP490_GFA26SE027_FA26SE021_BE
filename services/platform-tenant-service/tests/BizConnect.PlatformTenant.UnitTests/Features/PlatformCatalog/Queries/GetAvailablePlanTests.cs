using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAvailablePlan;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries;

// FN-015-01 Create and update platform packages
public sealed class GetAvailablePlanTests
{
    private readonly FakeCatalog _store = new();

    private Task<PlatformPlanDetailResponse> Read(GetAvailablePlanQuery request, CancellationToken ct = default) =>
        new GetAvailablePlanQueryHandler(_store).Handle(request, ct);

    [Fact, UnitCase("FN-015-01", "UTCID04", "N", Pre = "Active plan with one version", Input = "AA opens the plan for purchase",
        Return = "Plan detail and versions", Exception = "None")]
    public async Task FN015_01_UTCID04_ReturnsPlanVersions()
    {
        var result = await Read(new(_store.Plans[0].PlanId));

        Assert.Equal(_store.Plans[0].PlanId, result.PlanId);
        Assert.Single(result.Versions);
    }
}
