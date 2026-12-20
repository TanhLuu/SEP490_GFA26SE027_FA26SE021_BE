using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateFeature;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands.CreateFeature;

/// <summary>
/// Reject a duplicate feature definition before adding it to the catalogue.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateFeatureCommandHandlerTests
{
    private readonly FakeCatalog _store = new();

    private Task<FeatureDefinitionResponse> Create(CreateFeatureCommand request, CancellationToken ct = default) =>
        new CreateFeatureCommandHandler(_store, _store).Handle(request, ct);

    [Fact]
    public async Task CreatesSupportedDefinition()
    {
        var code = _store.Features[0].Code;
        _store.Features.RemoveAt(0);

        var result = await Create(new(new(code, "Capability", null, CatalogStatus.ACTIVE)));

        Assert.Equal(code, result.Code);
        Assert.Single(_store.Added.OfType<FeatureDefinition>());
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task RejectsDuplicateDefinition()
    {
        var code = _store.Features[0].Code;

        await Assert.ThrowsAsync<ConflictException>(() => Create(new(new(code, "Capability", null, CatalogStatus.ACTIVE))));
        Assert.Empty(_store.Added);
    }
}
