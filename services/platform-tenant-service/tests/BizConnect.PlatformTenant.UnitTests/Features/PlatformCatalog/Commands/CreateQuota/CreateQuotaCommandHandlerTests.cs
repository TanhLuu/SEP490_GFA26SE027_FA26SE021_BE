using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateQuota;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands.CreateQuota;

/// <summary>
/// Check supported quota codes and reject duplicate definitions.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateQuotaCommandHandlerTests
{
    private readonly FakeCatalog _store = new();

    private Task<QuotaDefinitionResponse> Create(CreateQuotaCommand request, CancellationToken ct = default) =>
        new CreateQuotaCommandHandler(_store, _store).Handle(request, ct);

    [Fact]
    public async Task CreatesSupportedDefinition()
    {
        var code = _store.Quotas[0].Code;
        _store.Quotas.RemoveAt(0);

        var result = await Create(new(new(code, "Quota", "forged-unit", null)));

        Assert.Equal(code, result.Code);
        Assert.Single(_store.Added.OfType<QuotaDefinition>());
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task RejectsDuplicateDefinition()
    {
        var code = _store.Quotas[0].Code;
        await Assert.ThrowsAsync<ConflictException>(() => Create(new(new(code, "Quota", "unit", null))));
    }

    [Fact]
    public async Task UnsupportedCodeBoundaryThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Create(new(new("UNKNOWN_QUOTA_CODE", "Quota", "unit", null))));
    }
}
