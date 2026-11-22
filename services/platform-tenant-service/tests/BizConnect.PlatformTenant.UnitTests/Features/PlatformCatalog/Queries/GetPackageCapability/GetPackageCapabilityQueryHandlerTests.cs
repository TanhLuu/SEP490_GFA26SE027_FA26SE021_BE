using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetPackageCapability;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries.GetPackageCapability;

public sealed class GetPackageCapabilityQueryHandlerTests
{
    private readonly FakeCatalog _catalog = new();
    private readonly FakeTenantStore _tenantStore = new();
    private readonly TestClock _clock = new();

    private PlatformCatalogActions Actions() =>
        new(_catalog, _catalog, _catalog, _catalog, _tenantStore, _clock, new TenantOperationsActions(_tenantStore));

    [Fact]
    public async Task ReturnsNullForEmptyTenantOrMismatchBound()
    {
        var handler = new GetPackageCapabilityQueryHandler(Actions());
        var res1 = await handler.Handle(new(Guid.Empty, "EVENT_CREATION", "community-event-service", "bound"), default);
        Assert.Null(res1);

        var tenantId = Guid.NewGuid();
        var res2 = await handler.Handle(new(tenantId, "EVENT_CREATION", "community-event-service", "wrong-bound"), default);
        Assert.Null(res2);
    }

    [Fact]
    public async Task ReturnsNullForDisallowedServiceOrCode()
    {
        var handler = new GetPackageCapabilityQueryHandler(Actions());
        var tenantId = Guid.NewGuid();
        var res = await handler.Handle(new(tenantId, "UNKNOWN_CODE", "community-event-service", tenantId.ToString("D")), default);
        Assert.Null(res);
    }
}
