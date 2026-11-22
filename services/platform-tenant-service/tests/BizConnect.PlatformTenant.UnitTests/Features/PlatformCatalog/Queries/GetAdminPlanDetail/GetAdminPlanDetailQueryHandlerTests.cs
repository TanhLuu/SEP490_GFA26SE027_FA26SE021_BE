using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAdminPlanDetail;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries.GetAdminPlanDetail;

public sealed class GetAdminPlanDetailQueryHandlerTests
{
    private readonly FakeCatalog _store = new();

    private Task<PlatformPlanDetailResponse> Read(GetAdminPlanDetailQuery request, CancellationToken ct = default) =>
        new GetAdminPlanDetailQueryHandler(_store).Handle(request, ct);

    [Fact]
    public async Task ReturnsPlanVersions()
    {
        var result = await Read(new(_store.Plans[0].PlanId));

        Assert.Equal(_store.Plans[0].PlanId, result.PlanId);
        Assert.Single(result.Versions);
    }
}
