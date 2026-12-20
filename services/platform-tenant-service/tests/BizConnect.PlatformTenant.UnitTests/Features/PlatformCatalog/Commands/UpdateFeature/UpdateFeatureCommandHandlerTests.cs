using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateFeature;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands.UpdateFeature;

/// <summary>
/// Persist the edited metadata of the selected feature definition.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateFeatureCommandHandlerTests
{
    private readonly FakeCatalog _store = new();

    private Task<FeatureDefinitionResponse> Update(UpdateFeatureCommand request, CancellationToken ct = default) =>
        new UpdateFeatureCommandHandler(_store, _store).Handle(request, ct);

    [Fact]
    public async Task UpdatesFeatureMetadata()
    {
        var row = _store.Features.First(f => !ImplementedCatalog.Definition.Features.Single(d => d.Code == f.Code).IsCore);

        var result = await Update(new(row.FeatureId, new("Renamed", null, CatalogStatus.INACTIVE)));

        Assert.Equal(("Renamed", CatalogStatus.INACTIVE), (result.Name, row.Status));
        Assert.Equal(1, _store.Saves);
    }
}
