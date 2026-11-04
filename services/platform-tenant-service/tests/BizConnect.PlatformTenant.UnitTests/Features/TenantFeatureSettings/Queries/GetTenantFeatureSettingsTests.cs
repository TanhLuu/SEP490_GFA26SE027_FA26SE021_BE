using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.GetTenantFeatureSettings;
using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantFeatureSettings.Queries;

// FN-017-02 Configure association features
public sealed class GetTenantFeatureSettingsTests
{
    private readonly TenantOperationsWorld world = new();
    public GetTenantFeatureSettingsTests()
    {
        world.Actor.IsSuperAdmin = false;
        world.Actor.Roles = ["ASSOCIATION_ADMIN"];
        world.Actor.Granted.Add(TenantPermissions.FeatureRead);
        TestData.Grant(world.Store, "AI_ACCESS");
    }
    private Task<BizConnect.PlatformTenant.Application.Features.TenantOperations.EffectiveEntitlementsResponse> Get(Guid? tenant = null) =>
        new GetTenantFeatureSettingsQueryHandler(world.Access(), world.Clock, world.Actions())
            .Handle(new(tenant ?? TestData.TenantId), default);

    [Fact, UnitCase("FN-017-02", "UTCID08", "N", Pre = "AA has read permission; purchased AI has no SA restriction", Input = "Read own feature settings", Return = "AI enabled by default; no writes", Exception = "None")]
    public async Task FN017_02_UTCID08_ReturnsOperationalFeatureSettings()
    {
        var result = await Get();
        Assert.Equal(TestData.TenantId, result.TenantId);
        Assert.True(Assert.Single(result.Features).OperationalEnabled);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact, UnitCase("FN-017-02", "UTCID12", "A", Pre = "AA may read own tenant", Input = "Read another tenant ID", Return = "Rejected before store read", Exception = "ForbiddenException")]
    public async Task FN017_02_UTCID12_CannotReadAnotherAssociation()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => Get(Guid.NewGuid()));
        Assert.Equal(0, world.Store.Reads);
    }

    [Fact, UnitCase("FN-017-02", "UTCID13", "A", Pre = "Custom staff without feature-read permission", Input = "Read feature settings", Return = "Rejected before store read", Exception = "ForbiddenException")]
    public async Task FN017_02_UTCID13_StaffRequiresExplicitReadPermission()
    {
        world.Actor.Roles = ["CONTENT_EDITOR"];
        world.Actor.Granted.Clear();
        await Assert.ThrowsAsync<ForbiddenException>(() => Get());
        Assert.Equal(0, world.Store.Reads);
    }
}
