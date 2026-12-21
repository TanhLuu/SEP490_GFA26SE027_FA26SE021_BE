using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SetTenantSubdomain;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Commands.SetTenantSubdomain;

/// <summary>
/// Normalize the label before checking ownership. A stale version or occupied label must leave the current
/// site unchanged.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SetTenantSubdomainCommandHandlerTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestClock _clock = new();

    private Task<TenantSubdomainView> Save(string label = " HBBA ", long? version = null) =>
        new SetTenantSubdomainCommandHandler(_store, _store, _clock, _store).Handle(new(TestData.TenantId, new(label, version ?? _store.Row!.Version)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task NormalizesAndPersistsLabel()
    {
        var before = _store.Row!.Version;

        var result = await Save();

        Assert.Equal("hbba", result.Subdomain);
        Assert.Equal(before + 1, result.Version);
        Assert.Equal("hbba", _store.Row.Subdomain);
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OccupiedLabelDoesNotReplaceCurrentSite()
    {
        _store.Taken.Add("hbba");
        var before = (_store.Row!.Subdomain, _store.Row.Version);

        await Assert.ThrowsAsync<ConflictException>(() => Save(" HBBA "));

        Assert.Equal(before, (_store.Row.Subdomain, _store.Row.Version));
        Assert.Equal(0, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionLeavesSiteUnchanged()
    {
        var before = (_store.Row!.Subdomain, _store.Row.Version);

        await Assert.ThrowsAsync<ConflictException>(() => Save(version: before.Version + 1));

        Assert.Equal(before, (_store.Row.Subdomain, _store.Row.Version));
        Assert.Equal(0, _store.Saves);
    }
}
