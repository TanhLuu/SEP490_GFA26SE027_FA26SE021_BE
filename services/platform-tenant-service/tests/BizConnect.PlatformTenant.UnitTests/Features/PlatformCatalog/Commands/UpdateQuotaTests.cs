using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateQuota;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands;

// FN-015-03 Manage the feature and quota catalog
public sealed class UpdateQuotaTests
{
    private readonly FakeCatalog _store = new();

    private Task<QuotaDefinitionResponse> Update(UpdateQuotaCommand request, CancellationToken ct = default) =>
        new UpdateQuotaCommandHandler(_store, _store).Handle(request, ct);

    [Fact, UnitCase("FN-015-03", "UTCID05", "N", Pre = "Quota with a system-owned unit", Input = "New name and client supplied unit",
        Return = "Name saved; system-owned unit retained", Exception = "None")]
    public async Task FN015_03_UTCID05_PreservesCanonicalQuotaUnit()
    {
        var row = _store.Quotas[0];
        var unit = row.Unit;

        var result = await Update(new(row.QuotaId, new("Renamed", "forged-unit", null)));

        Assert.Equal(("Renamed", unit), (result.Name, result.Unit));
        Assert.Equal(1, _store.Saves);
    }
}
