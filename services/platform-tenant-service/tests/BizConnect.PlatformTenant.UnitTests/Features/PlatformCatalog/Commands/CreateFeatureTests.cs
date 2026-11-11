using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateFeature;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands;

// FN-015-03 Manage the feature and quota catalog
public sealed class CreateFeatureTests
{
    private readonly FakeCatalog _store = new();

    private Task<FeatureDefinitionResponse> Create(CreateFeatureCommand request, CancellationToken ct = default) =>
        new CreateFeatureCommandHandler(_store, _store).Handle(request, ct);

    [Fact, UnitCase("FN-015-03", "UTCID01", "N", Pre = "Implemented feature code missing from the catalog", Input = "Implemented capability code not yet stored",
        Return = "One catalog definition created", Exception = "None")]
    public async Task FN015_03_UTCID01_CreatesSupportedDefinition()
    {
        var code = _store.Features[0].Code;
        _store.Features.RemoveAt(0);

        var result = await Create(new(new(code, "Capability", null, CatalogStatus.ACTIVE)));

        Assert.Equal(code, result.Code);
        Assert.Single(_store.Added.OfType<FeatureDefinition>());
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-015-03", "UTCID07", "A", Pre = "Definition already stored", Input = "Same canonical code",
        Return = "No duplicate insert", Exception = "ConflictException")]
    public async Task FN015_03_UTCID07_RejectsDuplicateDefinition()
    {
        var code = _store.Features[0].Code;

        await Assert.ThrowsAsync<ConflictException>(() => Create(new(new(code, "Capability", null, CatalogStatus.ACTIVE))));
        Assert.Empty(_store.Added);
    }
}
