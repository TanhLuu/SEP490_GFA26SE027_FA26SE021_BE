using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateFeature;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands;

// FN-015-03 Manage the feature and quota catalog
public sealed class UpdateFeatureTests
{
    private readonly FakeCatalog _store = new();

    private Task<FeatureDefinitionResponse> Update(UpdateFeatureCommand request, CancellationToken ct = default) =>
        new UpdateFeatureCommandHandler(_store, _store).Handle(request, ct);

    [Fact, UnitCase("FN-015-03", "UTCID04", "N", Pre = "Non-core feature ACTIVE", Input = "Non-core feature metadata",
        Return = "Name/status saved", Exception = "None")]
    public async Task FN015_03_UTCID04_UpdatesFeatureMetadata()
    {
        var row = _store.Features.First(f => !ImplementedCatalog.Definition.Features.Single(d => d.Code == f.Code).IsCore);

        var result = await Update(new(row.FeatureId, new("Renamed", null, CatalogStatus.INACTIVE)));

        Assert.Equal(("Renamed", CatalogStatus.INACTIVE), (result.Name, row.Status));
        Assert.Equal(1, _store.Saves);
    }
}
