using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdatePlan;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands.UpdatePlan;

/// <summary>
/// Editing plan metadata must preserve the terms previously purchased by associations.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdatePlanCommandHandlerTests
{
    private readonly FakeCatalog _store = new();
    private readonly FakeTenantStore _tenant = new();
    private readonly FakeAiAdministration _ai = new();
    private readonly TestClock _clock = new();
    private PlatformCatalogActions Actions() => new(_store, _store, _store, _store, _tenant, _clock, new TenantOperationsActions(_tenant));

    private Task<PlatformPlanResponse> Update(PlanConfigurationRequest? configuration = null) =>
        new UpdatePlanCommandHandler(_store, _store, _clock, Actions()).Handle(new(_store.Plans[0].PlanId, new("Renamed", "Description", CatalogStatus.ACTIVE, configuration)), default);

    [Fact]
    public async Task UpdatesMetadataWithoutReplacingPurchasedSnapshot()
    {
        var version = _store.Versions.Single();

        var result = await Update();

        Assert.Equal("Renamed", result.Name);
        Assert.Same(version, _store.Versions.Single());
        Assert.Empty(_store.Added);
        Assert.Equal(1, _store.Saves);
    }


    [Fact]
    public async Task NonExistentPlanThrowsNotFound()
    {
        var handler = new UpdatePlanCommandHandler(_store, _store, _clock, Actions());
        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.Handle(new(Guid.NewGuid(), new("Renamed", "Description", CatalogStatus.ACTIVE, null)), default));
    }

}
