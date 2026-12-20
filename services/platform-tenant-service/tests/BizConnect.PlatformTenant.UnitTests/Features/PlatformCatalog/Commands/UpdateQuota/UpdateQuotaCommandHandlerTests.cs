using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateQuota;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands.UpdateQuota;

/// <summary>
/// Preserve the canonical unit when updating a quota. Missing identifiers must not update another quota.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateQuotaCommandHandlerTests
{
    private readonly FakeCatalog _store = new();

    private Task<QuotaDefinitionResponse> Update(UpdateQuotaCommand request, CancellationToken ct = default) =>
        new UpdateQuotaCommandHandler(_store, _store).Handle(request, ct);

    [Fact]
    public async Task PreservesCanonicalQuotaUnit()
    {
        var row = _store.Quotas[0];
        var unit = row.Unit;

        var result = await Update(new(row.QuotaId, new("Renamed", "forged-unit", null)));

        Assert.Equal(("Renamed", unit), (result.Name, result.Unit));
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task MissingQuotaThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Update(new(Guid.NewGuid(), new("Renamed", "unit", null))));
    }

    [Fact]
    public async Task EmptyIdBoundaryThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Update(new(Guid.Empty, new("Renamed", "unit", null))));
    }
}
