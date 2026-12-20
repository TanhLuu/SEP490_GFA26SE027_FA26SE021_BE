using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.DeleteCatalogDefinition;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands.DeleteCatalogDefinition;

/// <summary>
/// Exercise removal of an unused catalogue definition.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DeleteCatalogDefinitionCommandHandlerTests
{
    private readonly FakeCatalog _store = new();

    private Task Delete(DeleteCatalogDefinitionCommand request, CancellationToken ct = default) =>
        new DeleteCatalogDefinitionCommandHandler(_store, _store, _store).Handle(request, ct);

    [Fact]
    public async Task DeletesUnusedDefinition()
    {
        var row = _store.Features.First(f => !ImplementedCatalog.Definition.Features.Single(d => d.Code == f.Code).IsCore);

        await Delete(new(row.FeatureId, true));

        Assert.Same(row, Assert.Single(_store.Removed));
        Assert.DoesNotContain(row, _store.Features);
        Assert.Equal(1, _store.Saves);
    }
}
