using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SetTenantSubdomain;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Commands;

// FN-014-01 Update permitted information and branding
public sealed class SetTenantSubdomainTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestClock _clock = new();

    private Task<TenantSubdomainView> Save(string label = " HBBA ", long? version = null) =>
        new SetTenantSubdomainCommandHandler(_store, _store, _clock, _store).Handle(new(TestData.TenantId, new(label, version ?? _store.Row!.Version)), default);

    [Fact, UnitCase("FN-014-01", "UTCID03", "N", Pre = "Association is provisioned and ACTIVE", Input = "Mixed-case label with whitespace",
        Return = "Normalized label saved; version advanced", Exception = "None")]
    public async Task FN014_01_UTCID03_NormalizesAndPersistsLabel()
    {
        var before = _store.Row!.Version;

        var result = await Save();

        Assert.Equal("hbba", result.Subdomain);
        Assert.Equal(before + 1, result.Version);
        Assert.Equal("hbba", _store.Row.Subdomain);
        Assert.Equal(1, _store.Saves);
    }
}
