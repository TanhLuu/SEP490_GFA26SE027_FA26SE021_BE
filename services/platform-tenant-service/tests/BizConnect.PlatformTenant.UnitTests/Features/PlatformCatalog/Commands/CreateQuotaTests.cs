using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateQuota;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands;

// FN-015-03 Manage the feature and quota catalog
public sealed class CreateQuotaTests
{
    private readonly FakeCatalog _store = new();

    private Task<QuotaDefinitionResponse> Create(CreateQuotaCommand request, CancellationToken ct = default) =>
        new CreateQuotaCommandHandler(_store, _store).Handle(request, ct);

    [Fact, UnitCase("FN-015-03", "UTCID02", "N", Pre = "Implemented quota code missing from the catalog", Input = "Implemented capability code not yet stored",
        Return = "One catalog definition created", Exception = "None")]
    public async Task FN015_03_UTCID02_CreatesSupportedDefinition()
    {
        var code = _store.Quotas[0].Code;
        _store.Quotas.RemoveAt(0);

        var result = await Create(new(new(code, "Quota", "forged-unit", null)));

        Assert.Equal(code, result.Code);
        Assert.Single(_store.Added.OfType<QuotaDefinition>());
        Assert.Equal(1, _store.Saves);
    }
}
