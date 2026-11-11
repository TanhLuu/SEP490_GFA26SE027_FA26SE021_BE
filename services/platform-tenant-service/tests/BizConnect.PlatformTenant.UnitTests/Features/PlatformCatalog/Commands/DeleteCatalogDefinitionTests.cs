using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.DeleteCatalogDefinition;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands;

// FN-015-03 Manage the feature and quota catalog
public sealed class DeleteCatalogDefinitionTests
{
    private readonly FakeCatalog _store = new();

    private Task Delete(DeleteCatalogDefinitionCommand request, CancellationToken ct = default) =>
        new DeleteCatalogDefinitionCommandHandler(_store, _store, _store).Handle(request, ct);

    [Fact, UnitCase("FN-015-03", "UTCID03", "N", Pre = "Non-core feature not used by any plan", Input = "Unused non-core feature",
        Return = "Definition removed", Exception = "None")]
    public async Task FN015_03_UTCID03_DeletesUnusedDefinition()
    {
        var row = _store.Features.First(f => !ImplementedCatalog.Definition.Features.Single(d => d.Code == f.Code).IsCore);

        await Delete(new(row.FeatureId, true));

        Assert.Same(row, Assert.Single(_store.Removed));
        Assert.DoesNotContain(row, _store.Features);
        Assert.Equal(1, _store.Saves);
    }
}
