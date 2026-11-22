using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.GetTenantFeatureSettings;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantFeatureSettings.Queries.GetTenantFeatureSettings;

public sealed class GetTenantFeatureSettingsQueryHandlerTests
{
    private readonly TenantOperationsWorld world = new();
    public GetTenantFeatureSettingsQueryHandlerTests()
    {
        world.Actor.IsSuperAdmin = false;
        world.Actor.Roles = ["ASSOCIATION_ADMIN"];
        world.Actor.Granted.Add(TenantPermissions.FeatureRead);
        TestData.Grant(world.Store, "AI_ACCESS");
    }
    private Task<BizConnect.PlatformTenant.Application.Features.TenantOperations.EffectiveEntitlementsResponse> Get(Guid? tenant = null) =>
        new GetTenantFeatureSettingsQueryHandler(world.Access(), world.Clock, world.Actions())
            .Handle(new(tenant ?? TestData.TenantId), default);

    [Fact]
    public async Task ReturnsOperationalFeatureSettings()
    {
        var result = await Get();
        Assert.Equal(TestData.TenantId, result.TenantId);
        Assert.True(Assert.Single(result.Features).OperationalEnabled);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact]
    public async Task CannotReadAnotherAssociation()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => Get(Guid.NewGuid()));
        Assert.Equal(0, world.Store.Reads);
    }

}
