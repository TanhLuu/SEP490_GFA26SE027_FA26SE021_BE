using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdatePlan;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands;

// FN-015-01 Create and update platform packages
public sealed class UpdatePlanTests
{
    private readonly FakeCatalog _store = new();
    private readonly FakeTenantStore _tenant = new();
    private readonly FakeAiAdministration _ai = new();
    private readonly TestClock _clock = new();
    private PlatformCatalogActions Actions() => new(_store, _store, _store, _store, _tenant, _clock, new TenantOperationsActions(_tenant));

    private Task<PlatformPlanResponse> Update(PlanConfigurationRequest? configuration = null) =>
        new UpdatePlanCommandHandler(_store, _store, _clock, Actions(), _ai).Handle(new(_store.Plans[0].PlanId, new("Renamed", "Description", CatalogStatus.ACTIVE, configuration)), default);

    [Fact, UnitCase("FN-015-01", "UTCID02", "N", Pre = "Plan with one purchased version", Input = "New name and description only",
        Return = "Metadata saved; purchased version unchanged", Exception = "None")]
    public async Task FN015_01_UTCID02_UpdatesMetadataWithoutReplacingPurchasedSnapshot()
    {
        var version = _store.Versions.Single();

        var result = await Update();

        Assert.Equal("Renamed", result.Name);
        Assert.Same(version, _store.Versions.Single());
        Assert.Empty(_store.Added);
        Assert.Equal(1, _store.Saves);
    }
}
