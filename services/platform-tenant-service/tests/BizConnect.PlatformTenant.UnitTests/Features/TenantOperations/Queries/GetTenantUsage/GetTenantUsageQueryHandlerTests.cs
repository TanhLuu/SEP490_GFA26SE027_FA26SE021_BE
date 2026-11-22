using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantUsage;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Queries.GetTenantUsage;

public sealed class GetTenantUsageQueryHandlerTests
{
    private readonly TenantOperationsWorld _w = new();
    private readonly FakeAiAdministration _usage = new();

    [Fact]
    public async Task RejectsInvertedUsagePeriod()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => new GetTenantUsageQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions(), _usage).Handle(new(TestData.TenantId, null, TestData.Now, TestData.Now.AddDays(-1)), default));
        Assert.Equal(0, _w.Store.Reads);
    }


    [Fact]
    public async Task ReturnsTenantUsageForValidPeriod()
    {
        var handler = new GetTenantUsageQueryHandler(_w.Store, _w.Access(), _w.Clock, _w.Actions(), _usage);
        var res = await handler.Handle(new(TestData.TenantId, null, TestData.Now.AddDays(-1), TestData.Now), default);
        Assert.NotNull(res);
    }

}
