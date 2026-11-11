using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ChangeTenantSuspension;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Commands;

// FN-013-02 Suspend, restore or reactivate
public sealed class ChangeTenantSuspensionTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();

    private Task<TenantLifecycleResponse> Change(bool suspend = true, long? version = null) =>
        new ChangeTenantSuspensionCommandHandler(_store, _store, _actor, _clock).Handle(new(TestData.TenantId, suspend, new() { Version = version ?? _store.Row!.Version, Reason = "Manual platform review" }), default);

    [Fact, UnitCase("FN-013-02", "UTCID02", "N", Pre = "Tenant suspended", Input = "Restore with current version",
        Return = "ACTIVE status restored", Exception = "None")]
    public async Task FN013_02_UTCID02_RestoresSuspendedTenant()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

        Assert.Equal(TenantStatus.ACTIVE, (await Change(false)).Status);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-013-02", "UTCID05", "A", Pre = "Tenant id unknown", Input = "Suspend with a reason", Return = "No lifecycle change", Exception = "NotFoundException")]
    public async Task FN013_02_UTCID05_UnknownTenant()
    {
        _store.Row = null;

        await Assert.ThrowsAsync<NotFoundException>(() => new ChangeTenantSuspensionCommandHandler(_store, _store, _actor, _clock)
            .Handle(new(TestData.TenantId, true, new() { Version = 1, Reason = "Manual platform review" }), default));
        Assert.Equal(0, _store.Saves);
    }

}
