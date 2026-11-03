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

    [Fact, UnitCase("FN-013-02", "UTCID02", "N", Pre = "Valid stored state", Input = "Manual suspension with current version",
        Return = "Suspended; legal ownership released; status notice, no IAM revocation", Exception = "None")]
    public async Task FN013_02_UTCID02_SuspendsWithoutRevokingIamGrants()
    {
        _store.Suspensions.Add(new() { TenantId = TestData.TenantId, SuspendedByCase = true, Version = 2 });

        var result = await Change();

        Assert.Equal(TenantStatus.SUSPENDED, result.Status);
        Assert.False(_store.Suspensions[0].SuspendedByCase);
        Assert.Equal(3, _store.Suspensions[0].Version);
        Assert.Equal("platform.tenant.status_changed.v1", Assert.Single(_store.Added.OfType<OutboxMessage>()).EventType);
    }

    [Fact, UnitCase("FN-013-02", "UTCID03", "N", Pre = "Tenant suspended", Input = "Restore with current version",
        Return = "ACTIVE status restored", Exception = "None")]
    public async Task FN013_02_UTCID03_RestoresSuspendedTenant()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

        Assert.Equal(TenantStatus.ACTIVE, (await Change(false)).Status);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-013-02", "UTCID04", "A", Pre = "Valid stored state", Input = "Stale tenant version",
        Return = "No lifecycle change", Exception = "ConflictException")]
    public async Task FN013_02_UTCID04_RejectsStaleAdministrativeDecision()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Change(version: 0));
        Assert.Equal(TenantStatus.ACTIVE, _store.Row!.Status);
        Assert.Empty(_store.Added);
        Assert.Equal(0, _store.Saves);
    }
}
