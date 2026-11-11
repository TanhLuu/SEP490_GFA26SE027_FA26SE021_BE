using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAdminPlanDetail;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries;

// FN-015-01 Create and update platform packages
public sealed class GetAdminPlanDetailTests
{
    private readonly FakeCatalog _store = new();

    private Task<PlatformPlanDetailResponse> Read(GetAdminPlanDetailQuery request, CancellationToken ct = default) =>
        new GetAdminPlanDetailQueryHandler(_store).Handle(request, ct);

    [Fact, UnitCase("FN-015-01", "UTCID03", "N", Pre = "Active plan with one version", Input = "SA opens the plan",
        Return = "Plan detail and versions", Exception = "None")]
    public async Task FN015_01_UTCID03_ReturnsPlanVersions()
    {
        var result = await Read(new(_store.Plans[0].PlanId));

        Assert.Equal(_store.Plans[0].PlanId, result.PlanId);
        Assert.Single(result.Versions);
    }
}
