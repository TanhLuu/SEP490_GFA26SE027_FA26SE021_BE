using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetPackageCapability;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries.GetPackageCapability;

/// <summary>
/// An empty tenant or mismatched capability binding must not grant access.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetPackageCapabilityQueryHandlerTests
{
    private readonly FakeCatalog _catalog = new();
    private readonly FakeTenantStore _tenantStore = new();
    private readonly TestClock _clock = new();

    private PlatformCatalogActions Actions() =>
        new(_catalog, _catalog, _catalog, _catalog, _tenantStore, _clock, new TenantOperationsActions(_tenantStore));

    [Trait("Type", "A")]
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

    [Trait("Type", "N")]
    [Fact]
    public async Task OnlyAllowedServiceCanReadPurchasedFeatureForBoundTenant()
    {
        TestData.Grant(_tenantStore, "VOTING");
        var tenant = TestData.TenantId;
        var handler = new GetPackageCapabilityQueryHandler(Actions());

        var allowed = await handler.Handle(new(tenant, "VOTING", "community-event-service", tenant.ToString("D")), default);
        var denied = await handler.Handle(new(tenant, "VOTING", "b2b-networking-service", tenant.ToString("D")), default);

        Assert.True(allowed?.IsEnabled);
        Assert.Null(denied);
    }
}
