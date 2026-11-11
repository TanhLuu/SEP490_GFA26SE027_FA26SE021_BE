using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantUsage;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Queries;

// FN-017-01 View features, quotas and usage
public sealed class GetTenantUsageTests
{
    private readonly TenantOperationsWorld _w = new();
    private readonly FakeAiAdministration _usage = new();

    [Fact, UnitCase("FN-017-01", "UTCID10", "B", Pre = "Usage period must start before it ends", Input = "End before start",
        Return = "No store query", Exception = "ApplicationValidationException")]
    public async Task FN017_01_UTCID10_RejectsInvertedUsagePeriod()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => new GetTenantUsageQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions(), _usage).Handle(new(TestData.TenantId, null, TestData.Now, TestData.Now.AddDays(-1)), default));
        Assert.Equal(0, _w.Store.Reads);
    }
}
